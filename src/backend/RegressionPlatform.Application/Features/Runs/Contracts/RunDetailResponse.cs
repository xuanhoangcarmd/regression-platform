namespace RegressionPlatform.Application.Features.Runs.Contracts;

/// <summary>Per-API execution statistics within a run.</summary>
public sealed record ApiRunStatistic(
    int ApiId,
    string ApiName,
    string Method,
    string Endpoint,
    int RequestCount,
    int PassedCount,
    int WarningCount,
    int FailedCount,
    double? AvgResponseTimeMs
);

/// <summary>Full detail for a single run (Summary tab).</summary>
public sealed record RunDetailResponse(
    long Id,
    string Title,
    string? Sprint,
    string? Description,
    string Environment,
    string RunType,
    string Status,
    int? TotalRequest,
    int? PassCount,
    int? WarningCount,
    int? FailedCount,
    DateTime? StartTime,
    DateTime? EndTime,
    long? DurationMs,
    DateTime CreatedDate,
    int ApiCount,
    IReadOnlyList<ApiRunStatistic> ApiStatistics,
    /// <summary>Language override; null = the configuration's language header value was used.</summary>
    string? Language,
    /// <summary>'Server' or 'Agent' (a Queued agent run = "Waiting for agent").</summary>
    string ExecutionMode = "Server",
    /// <summary>"name@machine" of the Execution Agent running it; null when not agent-owned.</summary>
    string? AgentName = null
);
