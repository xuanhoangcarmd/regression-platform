using RegressionPlatform.Application.Features.Agent.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Agent;

/// <summary>
/// Executes a run through an Execution Agent (any run can be executed by the server — web Start — or by an agent):
/// the platform keeps ownership, planning and storage; the agent only
/// performs the HTTP calls from an allowed machine. Implemented in Infrastructure (it reuses the run executor's
/// request building and response storage pipeline so agent and server results are identical).
/// </summary>
public interface IAgentRunService
{
    Task<IReadOnlyList<AgentAvailableRun>> GetAvailableRunsAsync(CancellationToken cancellationToken);

    Task<Result<AgentClaimResponse>> ClaimAsync(long runId, string agentName, string machineName, CancellationToken cancellationToken);

    Task<Result<AgentRunPlan>> GetPlanAsync(long runId, string lease, CancellationToken cancellationToken);

    Task<Result<AgentSubmitResponse>> SubmitResponsesAsync(
        long runId,
        string lease,
        IReadOnlyList<AgentResponseItem> items,
        CancellationToken cancellationToken
    );

    Task<AgentHeartbeatResponse> HeartbeatAsync(long runId, string lease, CancellationToken cancellationToken);

    Task<Result> CompleteAsync(long runId, string lease, CancellationToken cancellationToken);

    /// <summary>The agent user pressed Stop: the run becomes Cancelled (responses kept; Continue can finish it).</summary>
    Task<Result> StopAsync(long runId, string lease, CancellationToken cancellationToken);
}
