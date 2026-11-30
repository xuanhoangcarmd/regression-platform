using RegressionPlatform.Application.Features.Runs.Contracts;
using DomainEntities = RegressionPlatform.Domain.Entities;

namespace RegressionPlatform.Application.Features.Runs;

/// <summary>Data access used by the run executor (background worker). Implemented in Infrastructure.</summary>
public interface IRunExecutionRepository
{
    /// <summary>Run info needed to execute (project + environment), or null if the run is gone.</summary>
    Task<RunExecutionInfo?> GetExecutionInfoAsync(long runId, CancellationToken cancellationToken);

    /// <summary>API ids the run targets (from RunApi). Empty list = all project APIs.</summary>
    Task<IReadOnlyList<int>> GetTargetApiIdsAsync(long runId, CancellationToken cancellationToken);

    /// <summary>
    /// Active requests to execute for a dataset. When <paramref name="apiIds"/> is empty, returns all
    /// active requests in the dataset; otherwise only those whose API is in the set.
    /// </summary>
    Task<IReadOnlyList<RunnableRequest>> GetRunnableRequestsAsync(
        int datasetId,
        IReadOnlyList<int> apiIds,
        CancellationToken cancellationToken
    );

    /// <summary>Enabled ignore rules for the project (with the APIs each applies to).</summary>
    Task<IReadOnlyList<IgnoreRulePath>> GetIgnorePathsAsync(int projectId, CancellationToken cancellationToken);

    /// <summary>
    /// Persists one captured response — only while this instance still owns the Running run, and never
    /// twice for the same request (see <see cref="ResponseInsertResult"/>).
    /// </summary>
    Task<ResponseInsertResult> InsertResponseAsync(DomainEntities.RunResponse response, CancellationToken cancellationToken);

    /// <summary>
    /// Owner heartbeat for a Running run. Reclaims the run when an instance running older code
    /// finalized it while this owner is alive (see <see cref="HeartbeatResult"/>); Lost = stopped,
    /// re-run or failed for a stale heartbeat — the executor must stop.
    /// </summary>
    Task<HeartbeatResult> HeartbeatAsync(long runId, TimeSpan staleAfter, CancellationToken cancellationToken);

    // ---- Execution Agent (owner = the agent's lease instead of this server instance) ----

    /// <summary>Runs waiting for an Execution Agent: Queued runs of an environment in Agent mode, oldest first.</summary>
    Task<IReadOnlyList<Agent.Contracts.AgentWaitingRun>> GetWaitingAgentRunsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Atomically claims a waiting agent run for <paramref name="lease"/> (Queued → Running, owner + first heartbeat).
    /// False when the run is not Queued or its environment is not in Agent mode.
    /// </summary>
    Task<bool> TryClaimForAgentAsync(long runId, string lease, DateTime startTime, CancellationToken cancellationToken);

    /// <summary>Records the planned request total (for progress) while <paramref name="lease"/> owns the Running run.</summary>
    Task<bool> SetPlannedTotalAsync(long runId, string lease, int total, CancellationToken cancellationToken);

    /// <summary>Same as <see cref="InsertResponseAsync(DomainEntities.RunResponse, CancellationToken)"/> for an explicit owner.</summary>
    Task<ResponseInsertResult> InsertResponseAsync(DomainEntities.RunResponse response, string owner, CancellationToken cancellationToken);

    /// <summary>Same as <see cref="HeartbeatAsync(long, TimeSpan, CancellationToken)"/> for an explicit owner.</summary>
    Task<HeartbeatResult> HeartbeatAsync(long runId, TimeSpan staleAfter, string owner, CancellationToken cancellationToken);

    /// <summary>Finalizes the run if <paramref name="owner"/> still owns it while Running; false otherwise.</summary>
    Task<bool> CompleteOwnedRunAsync(long runId, string status, DateTime endTime, string owner, CancellationToken cancellationToken);

    /// <summary>Request ids that already have a stored response in the run (skipped when continuing).</summary>
    Task<IReadOnlySet<long>> GetStoredRequestIdsAsync(long runId, CancellationToken cancellationToken);

    /// <summary>One request's definition (method/endpoint/headers/query/body) by id, or null if gone.</summary>
    Task<RunnableRequest?> GetRunnableRequestAsync(long requestId, CancellationToken cancellationToken);

    /// <summary>Replaces a request's stored response in a run (delete old + insert new), atomically.</summary>
    Task ReplaceResponseAsync(DomainEntities.RunResponse response, CancellationToken cancellationToken);

    /// <summary>
    /// Recomputes a run's TotalRequest + Pass/Warning/Failed counts from its stored responses (same
    /// classification the executor uses). Keeps the run row consistent after a single-request re-run.
    /// </summary>
    Task RecalculateRunCountsAsync(long runId, CancellationToken cancellationToken);

    /// <summary>
    /// Atomically moves a Queued run to Running (sets StartTime) right before execution and claims it
    /// for this instance. Returns false if the run is no longer Queued (e.g. cancelled while waiting,
    /// or claimed by another instance) — the caller must skip it.
    /// </summary>
    Task<bool> TryMarkRunningAsync(long runId, DateTime startTime, CancellationToken cancellationToken);

    /// <summary>
    /// Recovery: finalizes as Failed every Running run whose owner has not sent a heartbeat for
    /// <paramref name="staleAfter"/> (process killed / restarted). Runs a live instance — here or on
    /// another machine sharing the DB — is executing are left alone. Returns the number recovered.
    /// </summary>
    Task<int> FailStaleRunsAsync(DateTime endTime, TimeSpan staleAfter, CancellationToken cancellationToken);

    /// <summary>
    /// Startup recovery: ids of Queued runs queued from this node (never started — safe to re-enqueue),
    /// oldest first. Runs queued by another instance sharing the DB are left to that instance.
    /// </summary>
    Task<IReadOnlyList<long>> GetQueuedRunIdsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Finalizes a run (Completed/Failed) with timing, totals, and execution-health counts — only if it
    /// is still Running under this instance (a lost run is never overwritten).
    /// </summary>
    /// <remarks>Totals + health counts are computed from the stored responses; DurationMs from StartTime.</remarks>
    Task CompleteRunAsync(long runId, string status, DateTime endTime, CancellationToken cancellationToken);
}
