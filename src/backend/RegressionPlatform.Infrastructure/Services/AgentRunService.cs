using System.Text.Json;
using Microsoft.Extensions.Logging;
using RegressionPlatform.Application.Features.Agent;
using RegressionPlatform.Application.Features.Agent.Contracts;
using RegressionPlatform.Application.Features.ProjectConfiguration;
using RegressionPlatform.Application.Features.Runs;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Infrastructure.Services;

/// <summary>
/// Server side of the Execution Agent. Ownership works exactly like the server executor: the agent's lease is
/// stored in Run.ExecutorInstance ("agent:name@machine|id"), it heart-beats, and every write checks it still
/// owns the Running run — so Stop / Re-run on the web and stale recovery all apply unchanged. Calls are planned
/// with the run executor's own URL / header logic and responses go through its storage pipeline.
/// </summary>
public sealed class AgentRunService(
    IRunExecutionRepository executionRepository,
    IRunRepository runRepository,
    IProjectConfigurationRepository configurationRepository,
    RunExecutor runExecutor,
    ILogger<AgentRunService> logger
) : IAgentRunService
{
    private const string LeasePrefix = "agent:";

    public Task<IReadOnlyList<AgentAvailableRun>> GetAvailableRunsAsync(CancellationToken cancellationToken) =>
        executionRepository.GetAvailableAgentRunsAsync(cancellationToken);

    public async Task<Result<AgentClaimResponse>> ClaimAsync(
        long runId,
        string agentName,
        string machineName,
        CancellationToken cancellationToken
    )
    {
        var run = await runRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
        {
            return Result<AgentClaimResponse>.NotFound(new Error("Run.NotFound", $"Run {runId} does not exist."));
        }

        // Continuing adds responses to the run; a compare reads them, so (like Continue on the web) not allowed.
        var continuing = run.Status is "Failed" or "Cancelled";
        if (continuing && await runRepository.HasCompareAsync(runId, cancellationToken))
        {
            return Result<AgentClaimResponse>.Conflict(new Error(
                "Agent.HasCompare",
                $"Run {runId} is used in a compare and cannot be continued. Create a new run instead."
            ));
        }

        // "agent:<name>@<machine>|<random>" — '|' ends the display part (see RunSql.AgentNameOfRun).
        var lease = $"{LeasePrefix}{Clean(agentName, 50)}@{Clean(machineName, 60)}|{Guid.NewGuid():N}";
        if (!await executionRepository.TryClaimForAgentAsync(runId, lease, DateTime.UtcNow, cancellationToken))
        {
            var current = await runRepository.GetByIdAsync(runId, cancellationToken);
            var reason = current?.Status switch
            {
                "Running" => $"Run {runId} is already running{(current.AgentName is null ? " on the server" : $" on {current.AgentName}")}.",
                "Completed" => $"Run {runId} is already Completed — use Re-run All on the web to run it again.",
                _ => $"Run {runId} is {current?.Status ?? "gone"} and cannot be taken now.",
            };
            return Result<AgentClaimResponse>.Conflict(new Error("Agent.NotClaimable", reason));
        }

        logger.LogInformation(
            "Run {RunId} ({Status}) {Action} by agent {Agent}.",
            runId,
            run.Status,
            continuing ? "continued" : "taken",
            lease[..lease.IndexOf('|')]
        );
        return Result<AgentClaimResponse>.Success(new AgentClaimResponse(
            lease,
            runId,
            run.Title,
            run.Sprint,
            run.Environment,
            (int)RunExecutor.HeartbeatInterval.TotalSeconds
        ));
    }

    public async Task<Result<AgentRunPlan>> GetPlanAsync(long runId, string lease, CancellationToken cancellationToken)
    {
        if (!await OwnsAsync(runId, lease, cancellationToken))
        {
            return Result<AgentRunPlan>.Conflict(NotOwner(runId));
        }

        var run = await executionRepository.GetExecutionInfoAsync(runId, cancellationToken);
        if (run is null)
        {
            return Result<AgentRunPlan>.NotFound(new Error("Run.NotFound", $"Run {runId} does not exist."));
        }

        var configurations = await configurationRepository.GetConfigurationsAsync(run.ProjectId, cancellationToken);
        var configuration = configurations.FirstOrDefault(c => string.Equals(c.Environment, run.Environment, StringComparison.OrdinalIgnoreCase));
        if (configuration is null || string.IsNullOrWhiteSpace(configuration.BaseUrl))
        {
            await executionRepository.CompleteOwnedRunAsync(runId, "Failed", DateTime.UtcNow, lease, cancellationToken);
            return Result<AgentRunPlan>.Conflict(new Error(
                "Agent.NoBaseUrl",
                $"No Base URL is configured for {run.Environment}; the run was marked Failed."
            ));
        }

        var baseUrl = configuration.BaseUrl.TrimEnd('/');
        var (environmentHeaders, languageHeaderKey) = runExecutor.BuildEnvironmentHeaders(configuration, run);

        // Same request selection as the server executor: target APIs, per-API limit, skip stored ones.
        var targetApiIds = await executionRepository.GetTargetApiIdsAsync(runId, cancellationToken);
        var requests = await executionRepository.GetRunnableRequestsAsync(run.DatasetId, targetApiIds, cancellationToken);
        if (run.RequestLimitPerApi is int limit && limit > 0)
        {
            requests = requests.GroupBy(request => request.ApiId).SelectMany(group => group.Take(limit)).ToList();
        }
        var stored = await executionRepository.GetStoredRequestIdsAsync(runId, cancellationToken);
        var remaining = requests.Where(request => !stored.Contains(request.RequestId)).ToList();
        var alreadyStored = requests.Count - remaining.Count;

        await executionRepository.SetPlannedTotalAsync(runId, lease, requests.Count, cancellationToken);

        var planned = remaining
            .Select(request =>
            {
                // Same order the server sends: environment headers, then the request's own (the run's
                // language header wins over a same-named request header).
                var headers = environmentHeaders.Select(header => new AgentPlanHeader(header.Key, header.Value)).ToList();
                headers.AddRange(
                    RunExecutor
                        .ParseStringMap(request.HeadersJson)
                        .Where(header => languageHeaderKey is null || !string.Equals(header.Key, languageHeaderKey, StringComparison.OrdinalIgnoreCase))
                        .Select(header => new AgentPlanHeader(header.Key, header.Value))
                );
                var body = RunExecutor.BodylessMethods.Contains(request.Method) || string.IsNullOrEmpty(request.RequestBody)
                    ? null
                    : request.RequestBody;
                return new AgentPlannedRequest(
                    request.RequestId,
                    request.ApiId,
                    request.Method,
                    RunExecutor.BuildUrl(baseUrl, request.Endpoint, request.QueryStringJson),
                    headers,
                    body
                );
            })
            .ToList();

        logger.LogInformation(
            "Run {RunId}: plan sent to agent ({Remaining} to run, {Stored} already stored).",
            runId,
            planned.Count,
            alreadyStored
        );
        return Result<AgentRunPlan>.Success(new AgentRunPlan(
            runId,
            run.Environment,
            Math.Max(1, run.MaxParallelApis),
            Math.Max(1, run.MaxParallelRequestsPerApi),
            requests.Count,
            alreadyStored,
            planned
        ));
    }

    public async Task<Result<AgentSubmitResponse>> SubmitResponsesAsync(
        long runId,
        string lease,
        IReadOnlyList<AgentResponseItem> items,
        CancellationToken cancellationToken
    )
    {
        var storedCount = 0;
        var duplicates = 0;
        foreach (var item in items)
        {
            var response = RunExecutor.CaptureResponse(
                runId,
                item.RequestId,
                item.StatusCode,
                item.Body,
                item.Headers is null ? null : JsonSerializer.Serialize(item.Headers),
                item.DurationMs,
                item.Error
            );
            var outcome = await executionRepository.InsertResponseAsync(response, lease, cancellationToken);
            if (outcome == ResponseInsertResult.NotOwner)
            {
                return Result<AgentSubmitResponse>.Success(new AgentSubmitResponse(storedCount, duplicates, Owned: false));
            }
            if (outcome == ResponseInsertResult.Duplicate)
            {
                duplicates++;
            }
            else
            {
                storedCount++;
            }
        }
        return Result<AgentSubmitResponse>.Success(new AgentSubmitResponse(storedCount, duplicates, Owned: true));
    }

    public async Task<AgentHeartbeatResponse> HeartbeatAsync(long runId, string lease, CancellationToken cancellationToken)
    {
        var beat = await executionRepository.HeartbeatAsync(runId, RunExecutor.StaleAfter, lease, cancellationToken);
        if (beat != HeartbeatResult.Lost)
        {
            return new AgentHeartbeatResponse(true, "Running");
        }
        var run = await runRepository.GetByIdAsync(runId, cancellationToken);
        return new AgentHeartbeatResponse(false, run?.Status);
    }

    public async Task<Result> CompleteAsync(long runId, string lease, CancellationToken cancellationToken)
    {
        if (!await executionRepository.CompleteOwnedRunAsync(runId, "Completed", DateTime.UtcNow, lease, cancellationToken))
        {
            return Result.Conflict(NotOwner(runId));
        }
        logger.LogInformation("Run {RunId} completed by agent.", runId);
        return Result.Success();
    }

    public async Task<Result> StopAsync(long runId, string lease, CancellationToken cancellationToken)
    {
        if (!await OwnsAsync(runId, lease, cancellationToken))
        {
            return Result.Conflict(NotOwner(runId));
        }
        await runRepository.MarkCancelledAsync(runId, DateTime.UtcNow, cancellationToken);
        logger.LogInformation("Run {RunId} stopped from the agent.", runId);
        return Result.Success();
    }

    private async Task<bool> OwnsAsync(long runId, string lease, CancellationToken cancellationToken) =>
        lease.StartsWith(LeasePrefix, StringComparison.Ordinal)
        && await executionRepository.HeartbeatAsync(runId, RunExecutor.StaleAfter, lease, cancellationToken) != HeartbeatResult.Lost;

    private static Error NotOwner(long runId) =>
        new("Agent.NotOwner", $"This agent no longer owns run {runId} (it was stopped, re-run or timed out).");

    /// <summary>Display-safe part of the lease: no '|' (separator) or '@', trimmed and capped.</summary>
    private static string Clean(string value, int maxLength)
    {
        var cleaned = new string((value ?? string.Empty).Where(c => c is not ('|' or '@') && !char.IsControl(c)).ToArray()).Trim();
        if (cleaned.Length == 0)
        {
            cleaned = "unknown";
        }
        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength];
    }
}
