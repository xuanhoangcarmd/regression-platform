namespace RegressionPlatform.Application.Features.Agent.Contracts;

/// <summary>Identity of the Execution Agent making a call (resolved from its token by the API).</summary>
public sealed record AgentCaller(string AgentName, string? Version);

/// <summary>Server facts an agent checks before running (minimum version, who it is authenticated as).</summary>
public sealed record AgentInfoResponse(string AgentName, string MinVersion, DateTime ServerTimeUtc);

/// <summary>
/// A run an Execution Agent can take: Pending (start it), Queued (take it before the server), Failed / Cancelled
/// (continue it — <paramref name="StoredResponses"/> are kept, only the missing requests run).
/// </summary>
public sealed record AgentAvailableRun(
    long RunId,
    string ProjectCode,
    string Title,
    string? Sprint,
    string Environment,
    string Status,
    string? Language,
    string? DatasetName,
    DateTime CreatedDate,
    int StoredResponses
);

/// <summary>
/// Result of claiming a run. <paramref name="Lease"/> identifies this agent session as the run's owner; send it
/// (header <c>X-Agent-Lease</c>) on every later call for the run.
/// </summary>
public sealed record AgentClaimResponse(
    string Lease,
    long RunId,
    string Title,
    string? Sprint,
    string Environment,
    int HeartbeatSeconds
);

/// <summary>One header of a prepared call, in send order (environment headers first, then the request's).</summary>
public sealed record AgentPlanHeader(string Key, string Value);

/// <summary>A fully prepared call: the agent sends it as-is (body as UTF-8 application/json when present).</summary>
public sealed record AgentPlannedRequest(
    long RequestId,
    int ApiId,
    string Method,
    string Url,
    IReadOnlyList<AgentPlanHeader> Headers,
    string? Body
);

/// <summary>
/// The work for a claimed run: requests still without a stored response, the run's parallelism, and the
/// total (already stored + to run) used for progress.
/// </summary>
public sealed record AgentRunPlan(
    long RunId,
    string Environment,
    int MaxParallelApis,
    int MaxParallelRequestsPerApi,
    int TotalRequests,
    int AlreadyStored,
    IReadOnlyList<AgentPlannedRequest> Requests
);

/// <summary>
/// One executed call sent back by an agent. A response: <paramref name="StatusCode"/> + <paramref name="Body"/>
/// (+ response headers). A failed call (network / timeout): <paramref name="Error"/>, no status.
/// </summary>
public sealed record AgentResponseItem(
    long RequestId,
    int? StatusCode,
    int DurationMs,
    string? Body,
    IReadOnlyDictionary<string, string>? Headers,
    string? Error
);

/// <summary>Outcome of a response batch. <paramref name="Owned"/> false = the run is no longer this agent's: stop.</summary>
public sealed record AgentSubmitResponse(int Stored, int Duplicates, bool Owned);

/// <summary>Heartbeat outcome. <paramref name="Owned"/> false = stopped / re-run / failed as stale: stop calling.</summary>
public sealed record AgentHeartbeatResponse(bool Owned, string? Status);
