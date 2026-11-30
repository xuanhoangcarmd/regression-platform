using System.Diagnostics;
using System.Text;
using System.Threading.Channels;

namespace RegressionPlatform.Agent;

/// <summary>Live counters shown in the window.</summary>
public sealed record RunProgress(int Total, int Done, int Passed, int Failed, int AlreadyStored);

/// <summary>How a run attempt ended.</summary>
public enum RunOutcome
{
    Completed,
    StoppedByUser,
    StoppedFromWeb,
    Failed,
}

/// <summary>
/// Executes one claimed run: takes the server's plan, calls each prepared request from this machine (the run's
/// parallelism; PROD capped at <see cref="ProdMaxConcurrency"/>), and streams responses back in batches while
/// heart-beating. The server owns the run: when a heartbeat or batch says it no longer belongs to us (Stop on the
/// web, Re-run, timeout) the agent stops calling. Plan contents are kept in memory only — never logged or saved.
/// </summary>
public sealed class RunExecution(AgentApiClient api, Action<string> log, Action<RunProgress> report)
{
    /// <summary>Max concurrent calls against PROD (LIVE), whatever the run's parallelism.</summary>
    public const int ProdMaxConcurrency = 2;

    /// <summary>Same per-call timeout as the server executor, so results are comparable.</summary>
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(30);

    private const int BatchMaxItems = 100;
    private const long BatchMaxBytes = 8L * 1024 * 1024;
    private static readonly TimeSpan BatchMaxWait = TimeSpan.FromSeconds(2);

    private static readonly HashSet<string> BodylessMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD" };

    public async Task<RunOutcome> RunAsync(ClaimResult claim, CancellationToken userStop)
    {
        var runId = claim.RunId;
        var lease = claim.Lease;

        // Trips on user Stop, on "not ours any more" (heartbeat / batch) or on a fatal send error.
        using var runCts = CancellationTokenSource.CreateLinkedTokenSource(userStop);
        var stoppedFromWeb = false;
        string? fatal = null;

        RunPlan plan;
        try
        {
            plan = await api.GetPlanAsync(runId, lease, runCts.Token);
        }
        catch (AgentApiException ex)
        {
            log($"Could not get the plan: {ex.Message}");
            return RunOutcome.Failed;
        }

        var isProd = string.Equals(plan.Environment, "PROD", StringComparison.OrdinalIgnoreCase);
        var maxApis = Math.Max(1, plan.MaxParallelApis);
        var maxPerApi = Math.Max(1, plan.MaxParallelRequestsPerApi);
        if (isProd && maxApis * maxPerApi > ProdMaxConcurrency)
        {
            maxApis = 1;
            maxPerApi = ProdMaxConcurrency;
            log($"PROD: limited to {ProdMaxConcurrency} concurrent calls.");
        }

        log($"Plan: {plan.Requests.Count} request(s) to run, {plan.AlreadyStored} already stored, parallel {maxApis}×{maxPerApi}.");

        var total = plan.TotalRequests;
        int done = plan.AlreadyStored, passed = 0, failed = 0;
        report(new RunProgress(total, done, passed, failed, plan.AlreadyStored));

        var results = Channel.CreateUnbounded<ResponseItem>(new UnboundedChannelOptions { SingleReader = true });

        // ---- heartbeat ----
        using var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(runCts.Token);
        var heartbeat = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(claim.HeartbeatSeconds, 5, 60)));
            try
            {
                while (await timer.WaitForNextTickAsync(heartbeatCts.Token))
                {
                    try
                    {
                        var beat = await api.HeartbeatAsync(runId, lease, heartbeatCts.Token);
                        if (!beat.Owned)
                        {
                            stoppedFromWeb = true;
                            log($"The run is no longer ours (now {beat.Status ?? "unknown"}) — stopping.");
                            runCts.Cancel();
                            return;
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        log($"Heartbeat failed ({ex.Message}); retrying.");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // finished
            }
        });

        // ---- sender: batches responses back to the server ----
        var sender = Task.Run(async () =>
        {
            var batch = new List<ResponseItem>();
            long batchBytes = 0;
            var reader = results.Reader;
            while (true)
            {
                bool more;
                try
                {
                    using var waitCts = new CancellationTokenSource(BatchMaxWait);
                    more = await reader.WaitToReadAsync(waitCts.Token);
                }
                catch (OperationCanceledException)
                {
                    more = true; // timer elapsed — flush what we have
                }

                while (reader.TryRead(out var item))
                {
                    batch.Add(item);
                    batchBytes += (item.Body?.Length ?? 0) * 2L + 512;
                    if (batch.Count >= BatchMaxItems || batchBytes >= BatchMaxBytes)
                    {
                        if (!await FlushAsync(batch))
                        {
                            return;
                        }
                        batchBytes = 0;
                    }
                }

                if (batch.Count > 0 && !await FlushAsync(batch))
                {
                    return;
                }
                batchBytes = 0;
                if (!more)
                {
                    return; // channel completed and drained
                }
            }

            async Task<bool> FlushAsync(List<ResponseItem> items)
            {
                for (var attempt = 1; ; attempt++)
                {
                    try
                    {
                        // Not tied to the user Stop: responses already executed are still worth keeping.
                        var result = await api.SubmitAsync(runId, lease, items, CancellationToken.None);
                        items.Clear();
                        if (!result.Owned)
                        {
                            stoppedFromWeb = true;
                            log("The server says this run is no longer ours — stopping.");
                            runCts.Cancel();
                            return false;
                        }
                        return true;
                    }
                    catch (Exception ex) when (attempt < 4 && ex is not AgentApiException { Status: System.Net.HttpStatusCode.Conflict })
                    {
                        log($"Sending results failed ({ex.Message}); retry {attempt}/3.");
                        await Task.Delay(TimeSpan.FromSeconds(2 * attempt));
                    }
                    catch (Exception ex)
                    {
                        fatal = $"Could not send results to the server: {ex.Message}";
                        log(fatal);
                        runCts.Cancel();
                        return false;
                    }
                }
            }
        });

        // ---- calls ----
        using var target = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = CallTimeout,
        };

        async ValueTask CallAsync(PlannedRequest request, CancellationToken ct)
        {
            var item = await ExecuteAsync(target, request, ct);
            await results.Writer.WriteAsync(item, ct);
            var ok = item.Error is null && item.StatusCode is < 400;
            Interlocked.Increment(ref done);
            if (ok)
            {
                Interlocked.Increment(ref passed);
            }
            else
            {
                Interlocked.Increment(ref failed);
            }
            report(new RunProgress(total, done, passed, failed, plan.AlreadyStored));
        }

        try
        {
            await Parallel.ForEachAsync(
                plan.Requests.GroupBy(request => request.ApiId),
                new ParallelOptions { MaxDegreeOfParallelism = maxApis, CancellationToken = runCts.Token },
                async (group, ct) =>
                    await Parallel.ForEachAsync(
                        group,
                        new ParallelOptions { MaxDegreeOfParallelism = maxPerApi, CancellationToken = ct },
                        async (request, innerCt) => await CallAsync(request, innerCt)
                    )
            );
        }
        catch (OperationCanceledException)
        {
            // user Stop / lost ownership / fatal send error — handled below
        }

        // Send everything already executed, then stop beating.
        results.Writer.TryComplete();
        await sender;
        heartbeatCts.Cancel();
        await heartbeat;

        if (fatal is not null)
        {
            return RunOutcome.Failed;
        }
        if (stoppedFromWeb)
        {
            return RunOutcome.StoppedFromWeb;
        }
        if (userStop.IsCancellationRequested)
        {
            try
            {
                await api.StopAsync(runId, lease, CancellationToken.None);
                log("Run stopped (Cancelled on the platform). Use Continue on the web to finish it later.");
            }
            catch (AgentApiException ex)
            {
                log($"Stop: {ex.Message}");
            }
            return RunOutcome.StoppedByUser;
        }

        try
        {
            await api.CompleteAsync(runId, lease, CancellationToken.None);
            log($"Run {runId} completed: {passed} passed, {failed} failed.");
            return RunOutcome.Completed;
        }
        catch (AgentApiException ex)
        {
            log($"Could not complete the run: {ex.Message}");
            return RunOutcome.Failed;
        }
    }

    /// <summary>
    /// Sends one prepared call exactly like the server executor: headers in plan order (TryAddWithoutValidation),
    /// JSON body as UTF-8 application/json, response headers joined with ", ". Network errors / timeouts become an
    /// error item (no status), like on the server.
    /// </summary>
    private static async Task<ResponseItem> ExecuteAsync(HttpClient client, PlannedRequest request, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Url);
            foreach (var header in request.Headers)
            {
                message.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
            if (!BodylessMethods.Contains(request.Method) && !string.IsNullOrEmpty(request.Body))
            {
                message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
            }

            using var response = await client.SendAsync(message, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            stopwatch.Stop();

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var header in response.Headers.Concat(response.Content.Headers))
            {
                headers[header.Key] = string.Join(", ", header.Value);
            }
            return new ResponseItem(request.RequestId, (int)response.StatusCode, Elapsed(stopwatch), body, headers, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            // Same text the server stores (e.g. the HttpClient timeout message after 30 s).
            return new ResponseItem(request.RequestId, null, Elapsed(stopwatch), null, null, ex.Message);
        }
    }

    private static int Elapsed(Stopwatch stopwatch) => (int)Math.Min(stopwatch.ElapsedMilliseconds, int.MaxValue);
}
