using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using RegressionPlatform.Application.Abstractions;
using RegressionPlatform.Application.Features.ProjectConfiguration;
using RegressionPlatform.Application.Features.Runs;
using RegressionPlatform.Application.Features.Runs.Contracts;
using DomainEntities = RegressionPlatform.Domain.Entities;

namespace RegressionPlatform.Infrastructure.Services;

/// <summary>
/// Executes a run: for each target request, calls the real API using the environment's Base URL +
/// headers (from Configurations), then stores the response via the canonical → hash pipeline.
/// Run lifecycle: the run arrives Queued; this claims it (Queued → Running, atomic — a run cancelled
/// while waiting is skipped) and finishes it Completed (or Failed on a fatal error).
/// </summary>
public sealed class RunExecutor(
    IRunExecutionRepository executionRepository,
    IProjectConfigurationRepository configurationRepository,
    ISecretProtector secretProtector,
    IHttpClientFactory httpClientFactory,
    IRunProgressTracker progressTracker,
    IRunCancellationRegistry cancellationRegistry,
    ILogger<RunExecutor> logger
) : IRunRequestExecutor
{
    public const string HttpClientName = "RunExecutor";

    /// <summary>A successful response slower than this (ms) counts as a Warning.</summary>
    private const int WarningThresholdMs = 2000;

    /// <summary>
    /// How often the owning executor refreshes Run.HeartbeatAt. Must stay well below
    /// <see cref="StaleAfter"/> so a live run is never mistaken for an orphan.
    /// </summary>
    public static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(20);

    /// <summary>A Running run without a heartbeat for this long is treated as orphaned by recovery.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(2);

    internal static readonly HashSet<string> BodylessMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD" };

    public async Task ExecuteAsync(long runId, CancellationToken stoppingToken)
    {
        var stopwatch = Stopwatch.StartNew();
        // Per-run cancellation token: trips on app shutdown (stoppingToken) OR a user Stop request.
        var registeredToken = cancellationRegistry.Register(runId, stoppingToken);
        // Also trips when this instance loses the run (heartbeat / insert sees another owner or status).
        using var ownershipCts = CancellationTokenSource.CreateLinkedTokenSource(registeredToken);
        var cancellationToken = ownershipCts.Token;
        var ownershipLost = false;
        using var heartbeatCts = new CancellationTokenSource();
        Task heartbeat = Task.CompletedTask;

        void LoseOwnership()
        {
            ownershipLost = true;
            ownershipCts.Cancel();
        }

        // Stop beating BEFORE finalizing: a beat after our own Completed/Failed would otherwise look
        // like a foreign overwrite and reclaim the run.
        async Task FinishAsync(string status, CancellationToken token)
        {
            heartbeatCts.Cancel();
            await heartbeat;
            await executionRepository.CompleteRunAsync(runId, status, DateTime.UtcNow, token);
        }

        try
        {
            var run = await executionRepository.GetExecutionInfoAsync(runId, cancellationToken);
            if (run is null)
            {
                logger.LogWarning("Run {RunId} disappeared before execution.", runId);
                return;
            }

            // Agent environment: the run waits (Queued = "Waiting for agent") for an Execution Agent
            // on an allowed machine to claim it; the server must not call that environment.
            if (string.Equals(run.ExecutionMode, "Agent", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogInformation("Run {RunId} ({Environment}) is executed by an agent; leaving it waiting.", runId, run.Environment);
                return;
            }

            // Claim the run (Queued → Running, atomic). 0 rows = it was cancelled (or otherwise
            // finalized / claimed elsewhere) while waiting in the queue — nothing to execute.
            if (!await executionRepository.TryMarkRunningAsync(runId, DateTime.UtcNow, cancellationToken))
            {
                logger.LogInformation("Run {RunId} is no longer Queued (cancelled while waiting); skipping.", runId);
                return;
            }

            // Heartbeat while we own the run, so recovery on any instance sharing the DB leaves it
            // alone; a failed beat (stopped / re-run / recovered elsewhere) stops this executor.
            heartbeat = RunHeartbeatAsync(runId, LoseOwnership, heartbeatCts.Token);

            // Resolve the environment configuration (Base URL + headers, secrets decrypted).
            var configurations = await configurationRepository.GetConfigurationsAsync(run.ProjectId, cancellationToken);
            var configuration = configurations.FirstOrDefault(c =>
                string.Equals(c.Environment, run.Environment, StringComparison.OrdinalIgnoreCase)
            );

            if (configuration is null || string.IsNullOrWhiteSpace(configuration.BaseUrl))
            {
                logger.LogWarning(
                    "Run {RunId} has no Base URL configured for environment {Environment}; marking Failed.",
                    runId,
                    run.Environment
                );
                await FinishAsync("Failed", cancellationToken);
                return;
            }

            var baseUrl = configuration.BaseUrl.TrimEnd('/');
            var (environmentHeaders, languageHeaderKey) = BuildEnvironmentHeaders(configuration, run);

            var targetApiIds = await executionRepository.GetTargetApiIdsAsync(runId, cancellationToken);
            var requests = await executionRepository.GetRunnableRequestsAsync(run.DatasetId, targetApiIds, cancellationToken);

            // Optional cap: at most N requests per API (requests come ordered by id, so we take the first N).
            if (run.RequestLimitPerApi is int limit && limit > 0)
            {
                requests = requests
                    .GroupBy(request => request.ApiId)
                    .SelectMany(group => group.Take(limit))
                    .ToList();
            }

            // Track live progress in memory (not persisted).
            progressTracker.Start(runId, requests.Count);

            // Continue: requests that already have a stored response (from an earlier, interrupted
            // segment of this run) are counted as done and not executed again.
            var stored = await executionRepository.GetStoredRequestIdsAsync(runId, cancellationToken);
            if (stored.Count > 0)
            {
                var remaining = requests.Where(request => !stored.Contains(request.RequestId)).ToList();
                for (var i = 0; i < requests.Count - remaining.Count; i++)
                {
                    progressTracker.Increment(runId);
                }
                logger.LogInformation(
                    "Run {RunId}: continuing — {Done} request(s) already stored, {Remaining} to run.",
                    runId,
                    requests.Count - remaining.Count,
                    remaining.Count
                );
                requests = remaining;
            }

            var client = httpClientFactory.CreateClient(HttpClientName);
            var counts = new HealthCounts();

            // Executes ONE request end-to-end: call → store → progress → classify.
            // Counters use Interlocked so this is safe to run concurrently (parallel modes).
            async Task ProcessAsync(RunnableRequest request)
            {
                var response = await ExecuteRequestAsync(client, runId, baseUrl, environmentHeaders, request, cancellationToken, languageHeaderKey);
                var outcome = await executionRepository.InsertResponseAsync(response, cancellationToken);
                if (outcome == ResponseInsertResult.NotOwner)
                {
                    // Possibly an older-code instance just finalized the run: reclaim it and retry once.
                    if (await executionRepository.HeartbeatAsync(runId, StaleAfter, cancellationToken) == HeartbeatResult.Reclaimed)
                    {
                        logger.LogWarning("Run {RunId} was finalized by another instance while running here; reclaimed.", runId);
                        outcome = await executionRepository.InsertResponseAsync(response, cancellationToken);
                    }
                    if (outcome == ResponseInsertResult.NotOwner)
                    {
                        LoseOwnership();
                        cancellationToken.ThrowIfCancellationRequested();
                    }
                }
                progressTracker.Increment(runId);
                if (outcome == ResponseInsertResult.Duplicate)
                {
                    logger.LogWarning("Run {RunId}: request {RequestId} already has a response; skipped.", runId, request.RequestId);
                    return;
                }

                // Classify for execution-health metrics: failed → warning (slow) → pass.
                if (IsFailed(response))
                {
                    Interlocked.Increment(ref counts.Failed);
                }
                else if (response.DurationMs is int durationMs && durationMs > WarningThresholdMs)
                {
                    Interlocked.Increment(ref counts.Warning);
                }
                else
                {
                    Interlocked.Increment(ref counts.Pass);
                }
            }

            // Concurrency knobs (guarded ≥ 1). 1 × 1 keeps the original sequential path unchanged.
            var maxApis = Math.Max(1, run.MaxParallelApis);
            var maxRequestsPerApi = Math.Max(1, run.MaxParallelRequestsPerApi);

            if (maxApis == 1 && maxRequestsPerApi == 1)
            {
                foreach (var request in requests)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await ProcessAsync(request);
                }
            }
            else
            {
                // Nested parallelism: up to `maxApis` API groups at once; within each group up to
                // `maxRequestsPerApi` requests at once. Effective concurrency = maxApis × maxRequestsPerApi.
                var apiGroups = requests.GroupBy(request => request.ApiId).ToList();
                await Parallel.ForEachAsync(
                    apiGroups,
                    new ParallelOptions { MaxDegreeOfParallelism = maxApis, CancellationToken = cancellationToken },
                    async (group, _) =>
                        await Parallel.ForEachAsync(
                            group,
                            new ParallelOptions { MaxDegreeOfParallelism = maxRequestsPerApi, CancellationToken = cancellationToken },
                            async (request, _) => await ProcessAsync(request)
                        )
                );
            }

            stopwatch.Stop();
            await FinishAsync("Completed", cancellationToken);
            logger.LogInformation(
                "Run {RunId} completed: {Total} request(s) executed now (pass {Pass}, warning {Warning}, failed {Failed}) in {Elapsed}ms.",
                runId, requests.Count, counts.Pass, counts.Warning, counts.Failed, stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw; // app shutdown — leave the run as Running; do not mark Failed/Cancelled.
        }
        catch (OperationCanceledException) when (ownershipLost)
        {
            // Stopped / re-run / recovered from another instance: the run's state belongs to whoever
            // changed it — stop without writing anything.
            logger.LogWarning("Run {RunId} is no longer owned by this instance; execution stopped.", runId);
        }
        catch (OperationCanceledException)
        {
            // User Stop — the stop request already set the run to 'Cancelled'; just stop quietly.
            logger.LogInformation("Run {RunId} was cancelled by a stop request.", runId);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(ex, "Run {RunId} failed during execution.", runId);
            await FinishAsync("Failed", CancellationToken.None);
        }
        finally
        {
            heartbeatCts.Cancel();
            await heartbeat;
            // Always free the per-run cancellation source + in-memory progress (completed/failed/cancelled).
            cancellationRegistry.Remove(runId);
            progressTracker.Remove(runId);
        }
    }

    /// <summary>
    /// Refreshes the run's heartbeat every <see cref="HeartbeatInterval"/> until cancelled (reclaiming
    /// the run if an older-code instance finalized it meanwhile). When a beat finds the run lost
    /// (stopped / re-run / failed as stale), calls <paramref name="onLost"/> and ends.
    /// A transient DB error only skips that beat (the next one retries).
    /// </summary>
    private async Task RunHeartbeatAsync(long runId, Action onLost, CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(HeartbeatInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    var result = await executionRepository.HeartbeatAsync(runId, StaleAfter, cancellationToken);
                    if (result == HeartbeatResult.Lost)
                    {
                        onLost();
                        return;
                    }
                    if (result == HeartbeatResult.Reclaimed)
                    {
                        logger.LogWarning("Run {RunId} was finalized by another instance while running here; reclaimed.", runId);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Run {RunId}: heartbeat failed; retrying on the next tick.", runId);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Execution finished — stop beating.
        }
    }

    /// <summary>
    /// Re-runs a single request of an existing run: resolves the environment config, calls the API again,
    /// replaces that request's stored response, and recomputes the run's health counts so the summary/list
    /// stay consistent. (Ignore/extract rules are applied at compare time, not here.)
    /// </summary>
    public async Task<bool> RerunRequestAsync(long runId, long requestId, CancellationToken cancellationToken)
    {
        var run = await executionRepository.GetExecutionInfoAsync(runId, cancellationToken);
        if (run is null)
        {
            return false;
        }

        var configurations = await configurationRepository.GetConfigurationsAsync(run.ProjectId, cancellationToken);
        var configuration = configurations.FirstOrDefault(c =>
            string.Equals(c.Environment, run.Environment, StringComparison.OrdinalIgnoreCase)
        );
        if (configuration is null || string.IsNullOrWhiteSpace(configuration.BaseUrl))
        {
            logger.LogWarning("Re-run of request {RequestId} in run {RunId} skipped: no Base URL for {Environment}.", requestId, runId, run.Environment);
            return false;
        }

        var request = await executionRepository.GetRunnableRequestAsync(requestId, cancellationToken);
        if (request is null)
        {
            return false;
        }

        var baseUrl = configuration.BaseUrl.TrimEnd('/');
        var (environmentHeaders, languageHeaderKey) = BuildEnvironmentHeaders(configuration, run);

        var client = httpClientFactory.CreateClient(HttpClientName);
        var response = await ExecuteRequestAsync(client, runId, baseUrl, environmentHeaders, request, cancellationToken, languageHeaderKey);

        await executionRepository.ReplaceResponseAsync(response, cancellationToken);
        await executionRepository.RecalculateRunCountsAsync(runId, cancellationToken);
        logger.LogInformation("Re-ran request {RequestId} in run {RunId}: status {StatusCode}.", requestId, runId, response.StatusCode);
        return true;
    }

    /// <summary>Mutable health tallies; incremented with Interlocked so parallel workers stay correct.</summary>
    private sealed class HealthCounts
    {
        public int Pass;
        public int Warning;
        public int Failed;
    }

    /// <summary>A request "failed" if no response (network error) or the API returned HTTP &gt;= 400.</summary>
    private static bool IsFailed(DomainEntities.RunResponse response) =>
        response.ErrorMessage is not null || response.StatusCode is null || response.StatusCode >= 400;

    private async Task<DomainEntities.RunResponse> ExecuteRequestAsync(
        HttpClient client,
        long runId,
        string baseUrl,
        IReadOnlyDictionary<string, string> environmentHeaders,
        RunnableRequest request,
        CancellationToken cancellationToken,
        string? languageHeaderKey = null
    )
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var url = BuildUrl(baseUrl, request.Endpoint, request.QueryStringJson);
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), url);

            ApplyHeaders(message, environmentHeaders);
            // The run's language override wins over a same-named header on the request itself.
            ApplyHeaders(message, ParseStringMap(request.HeadersJson), skipKey: languageHeaderKey);

            if (!BodylessMethods.Contains(request.Method) && !string.IsNullOrEmpty(request.RequestBody))
            {
                message.Content = new StringContent(request.RequestBody, Encoding.UTF8, "application/json");
            }

            using var response = await client.SendAsync(message, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            stopwatch.Stop();

            // Store the FULL response (formatted, all fields kept) and hash the SAME full canonical body.
            // The hash is a pure identity check for the compare engine's fast path; ignore/extract rules
            // are applied fresh AT COMPARE TIME (deep path). Baking capture-time ignore rules into this
            // hash made the fast path wrongly classify Unchanged when a rule was later disabled/removed
            // (two bodies that differ only in a then-ignored field hashed equal).
            //
            // The body is stored in its ORIGINAL key order (as the API returned it). ResponseHash stays the
            // key-sorted canonical hash (order-insensitive — the default compare); ResponseOrderedHash is
            // the original-order hash used by strict-order compares.
            return CaptureResponse(
                runId,
                request.RequestId,
                (int)response.StatusCode,
                body,
                SerializeHeaders(response),
                (int)Math.Min(stopwatch.ElapsedMilliseconds, int.MaxValue),
                error: null
            );
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Network/timeout/invalid request → record the failure for this request and continue the run.
            stopwatch.Stop();
            return CaptureResponse(
                runId,
                request.RequestId,
                statusCode: null,
                body: null,
                headersJson: null,
                (int)Math.Min(stopwatch.ElapsedMilliseconds, int.MaxValue),
                ex.Message
            );
        }
    }

    /// <summary>
    /// Turns one executed call into a stored response — the single place the storage pipeline lives, used
    /// by the server executor AND by responses an Execution Agent sends back, so both store identically.
    /// A response (<paramref name="statusCode"/> set, no <paramref name="error"/>) is kept FULL in its original
    /// key order; ResponseHash = key-sorted canonical hash (order-insensitive compares), ResponseOrderedHash =
    /// original-order hash (strict-order compares). Ignore / extract rules are applied at compare time, not
    /// here, so the hash stays a pure identity check. A failed call (error / no status) stores only the error.
    /// </summary>
    internal static DomainEntities.RunResponse CaptureResponse(
        long runId,
        long requestId,
        int? statusCode,
        string? body,
        string? headersJson,
        int durationMs,
        string? error
    )
    {
        if (error is not null || statusCode is null)
        {
            return new DomainEntities.RunResponse
            {
                RunId = runId,
                RequestId = requestId,
                StatusCode = null,
                DurationMs = durationMs,
                ResponseHash = null,
                ResponseJson = null,
                ResponseSize = null,
                ErrorMessage = Truncate(string.IsNullOrWhiteSpace(error) ? "No response." : error, 2000),
            };
        }

        var canonical = ResponseCanonicalizer.Process(body ?? string.Empty, []);
        var original = ResponseCanonicalizer.ProcessOrdered(body ?? string.Empty, []);
        return new DomainEntities.RunResponse
        {
            RunId = runId,
            RequestId = requestId,
            StatusCode = statusCode,
            DurationMs = durationMs,
            ResponseHash = canonical.Hash,
            ResponseOrderedHash = original.Hash,
            ResponseJson = original.Canonical,
            ResponseHeaders = headersJson,
            ResponseSize = Encoding.UTF8.GetByteCount(original.Canonical),
            ErrorMessage = null,
        };
    }

    /// <summary>
    /// The environment's headers (secrets decrypted). When the run sets a Language and the configuration
    /// marks a language header, that header's value is replaced by the run's language; its key is
    /// returned so request-level headers can't override it. Otherwise the key is null.
    /// </summary>
    internal (Dictionary<string, string> Headers, string? LanguageHeaderKey) BuildEnvironmentHeaders(
        DomainEntities.ProjectConfiguration configuration,
        RunExecutionInfo run
    )
    {
        var headers = ReadConfiguredHeaders(configuration);
        if (string.IsNullOrWhiteSpace(run.Language))
        {
            return (headers, null);
        }

        var languageHeader = configuration.Headers.FirstOrDefault(header =>
            header.IsLanguage && !string.IsNullOrWhiteSpace(header.HeaderKey)
        );
        if (languageHeader is null)
        {
            logger.LogWarning(
                "Run {RunId} sets Language '{Language}' but the {Environment} configuration has no header marked as language; using the configured headers.",
                run.Id,
                run.Language,
                run.Environment
            );
            return (headers, null);
        }

        headers[languageHeader.HeaderKey] = run.Language.Trim();
        return (headers, languageHeader.HeaderKey);
    }

    private Dictionary<string, string> ReadConfiguredHeaders(DomainEntities.ProjectConfiguration configuration)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in configuration.Headers)
        {
            if (string.IsNullOrWhiteSpace(header.HeaderKey))
            {
                continue;
            }

            if (header.IsSecret)
            {
                headers[header.HeaderKey] =
                    header.SecretValueEncrypted is { Length: > 0 } ? secretProtector.Decrypt(header.SecretValueEncrypted) : string.Empty;
            }
            else
            {
                headers[header.HeaderKey] = header.HeaderValue ?? string.Empty;
            }
        }
        return headers;
    }

    private static void ApplyHeaders(
        HttpRequestMessage message,
        IReadOnlyDictionary<string, string> headers,
        string? skipKey = null
    )
    {
        foreach (var (key, value) in headers)
        {
            if (skipKey is not null && string.Equals(key, skipKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Content headers (e.g. Content-Type) are rejected here and handled by the body content; that's fine.
            message.Headers.TryAddWithoutValidation(key, value);
        }
    }

    // Path template placeholders like {vin} or {odometer} (no slash/brace inside).
    private static readonly Regex PathParameterPattern = new(@"\{([^{}/]+)\}", RegexOptions.Compiled);

    internal static string BuildUrl(string baseUrl, string endpoint, string? queryStringJson)
    {
        var path = string.IsNullOrEmpty(endpoint) ? string.Empty : (endpoint.StartsWith('/') ? endpoint : "/" + endpoint);

        var query = ParseStringMap(queryStringJson);

        // Substitute {placeholder} path parameters from the query map (case-insensitive). A field that
        // fills a placeholder is CONSUMED, so it does not also become a query-string parameter. This
        // lets one imported JSON carry both path params (vin, odometer) and query params (region, …).
        path = SubstitutePathParameters(path, query);

        var url = baseUrl + path;
        if (query.Count == 0)
        {
            return url;
        }

        var queryString = string.Join('&', query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return url + (url.Contains('?') ? '&' : '?') + queryString;
    }

    /// <summary>
    /// Replaces each <c>{name}</c> in the endpoint with the matching field from <paramref name="query"/>
    /// (URL-encoded), removing consumed fields. A field that is missing, JSON null or empty has no value:
    /// <list type="bullet">
    /// <item>In the endpoint's query part, a <c>key={name}</c> pair without a value is DROPPED, so the API
    /// binds its default/null (<c>?year={year}</c> → no <c>year</c>; sending <c>year=null</c> fails to bind
    /// an int with "The value 'null' is not valid").</item>
    /// <item>In the path, where a segment can't be dropped, it becomes the literal <c>null</c>.</item>
    /// </list>
    /// </summary>
    private static string SubstitutePathParameters(string path, Dictionary<string, string> query)
    {
        if (path.IndexOf('{') < 0)
        {
            return path;
        }

        var questionMark = path.IndexOf('?');
        var pathPart = questionMark < 0 ? path : path[..questionMark];
        var queryPart = questionMark < 0 ? null : path[(questionMark + 1)..];

        pathPart = PathParameterPattern.Replace(pathPart, match =>
            Uri.EscapeDataString(TakeValue(query, match.Groups[1].Value) ?? MissingPathValue));
        if (queryPart is null)
        {
            return pathPart;
        }

        var pairs = new List<string>();
        foreach (var pair in queryPart.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=');
            var rawValue = equals < 0 ? string.Empty : pair[(equals + 1)..];
            var whole = PathParameterPattern.Match(rawValue);
            if (whole.Success && whole.Length == rawValue.Length)
            {
                // "key={name}" — keep the pair only when the field has a value.
                var value = TakeValue(query, whole.Groups[1].Value);
                if (value is not null)
                {
                    pairs.Add($"{pair[..(equals + 1)]}{Uri.EscapeDataString(value)}");
                }
                continue;
            }
            // Fixed value or mixed text ("v={major}.{minor}"): substitute, missing parts become empty.
            pairs.Add(PathParameterPattern.Replace(pair, match =>
                Uri.EscapeDataString(TakeValue(query, match.Groups[1].Value) ?? string.Empty)));
        }
        return pairs.Count == 0 ? pathPart : $"{pathPart}?{string.Join('&', pairs)}";
    }

    /// <summary>Removes and returns a placeholder's field value; null when missing, JSON null or blank.</summary>
    private static string? TakeValue(Dictionary<string, string> query, string name)
    {
        if (!query.Remove(name.Trim(), out var value) || string.IsNullOrWhiteSpace(value) || value == "null")
        {
            return null;
        }
        return value;
    }

    /// <summary>Sent in place of a PATH placeholder that has no value (a path segment can't be omitted).</summary>
    private const string MissingPathValue = "null";

    /// <summary>Parses a JSON object of string-ish values into a map; returns empty for null/invalid input.</summary>
    internal static Dictionary<string, string> ParseStringMap(string? json)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json))
        {
            return map;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return map;
            }
            foreach (var property in document.RootElement.EnumerateObject())
            {
                map[property.Name] =
                    property.Value.ValueKind == JsonValueKind.String
                        ? property.Value.GetString() ?? string.Empty
                        : property.Value.GetRawText();
            }
        }
        catch (JsonException)
        {
            // Not a JSON object — ignore (no headers/query applied).
        }
        return map;
    }

    /// <summary>Serializes the response (and content) headers as a JSON object of name → joined value(s).</summary>
    private static string SerializeHeaders(HttpResponseMessage response)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in response.Headers.Concat(response.Content.Headers))
        {
            headers[header.Key] = string.Join(", ", header.Value);
        }
        return JsonSerializer.Serialize(headers);
    }

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];
}
