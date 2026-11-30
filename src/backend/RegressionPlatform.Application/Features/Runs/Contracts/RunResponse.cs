namespace RegressionPlatform.Application.Features.Runs.Contracts;

/// <summary>Response DTO for a regression run.</summary>
public sealed record RunResponse(
    long Id,
    string Title,
    string? Description,
    string Environment,
    string RunType,
    string Status,
    int? RequestLimitPerApi,
    int? TotalRequest,
    /// <summary>Requests executed so far (live, while Running); null otherwise.</summary>
    int? ExecutedRequest,
    int? PassCount,
    int? WarningCount,
    int? FailedCount,
    long? DurationMs,
    DateTime CreatedDate,
    /// <summary>Live % while Running (from the in-memory tracker); null otherwise.</summary>
    int? ProgressPercent,
    /// <summary>True if this run is used (as baseline/current) in any comparison — then it can't be deleted.</summary>
    bool HasCompare,
    /// <summary>Sprint the run belongs to; null only for runs created before the column.</summary>
    string? Sprint,
    /// <summary>Dataset the run executes (null only if it no longer exists).</summary>
    int? DatasetId,
    string? DatasetName,
    // Language override for the configuration's language header; null = the configured value is used.
    string? Language,
    /// <summary>Language in the run's environment configuration (header marked as language); used when Language is null.</summary>
    string? ConfiguredLanguage,
    /// <summary>Who executes the run's environment: 'Server' or 'Agent' (a Queued agent run = "Waiting for agent").</summary>
    string ExecutionMode,
    /// <summary>"name@machine" of the Execution Agent running it; null when not agent-owned.</summary>
    string? AgentName
)
{
    /// <summary>
    /// APIs the run targets (its RunApi rows, or every API of its dataset when none were picked).
    /// Filled by the run-list query only; empty elsewhere.
    /// </summary>
    public IReadOnlyList<RunApiRef> Apis { get; init; } = [];
}

/// <summary>An API targeted by a run (for the run-list API filter).</summary>
public sealed record RunApiRef(long RunId, int ApiId, string ApiName);
