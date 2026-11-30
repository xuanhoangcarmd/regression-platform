using MediatR;
using RegressionPlatform.Application.Features.Agent.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Agent.Queries;

/// <summary>Runs an Execution Agent can take (Pending / Queued / recent Failed or Cancelled).</summary>
public sealed record GetAvailableAgentRunsQuery : IRequest<Result<IReadOnlyList<AgentAvailableRun>>>;

/// <summary>The prepared calls of a run the agent owns (only requests without a stored response).</summary>
public sealed record GetAgentRunPlanQuery(long RunId, string Lease) : IRequest<Result<AgentRunPlan>>;

public sealed class GetAvailableAgentRunsQueryHandler(IAgentRunService service)
    : IRequestHandler<GetAvailableAgentRunsQuery, Result<IReadOnlyList<AgentAvailableRun>>>
{
    public async Task<Result<IReadOnlyList<AgentAvailableRun>>> Handle(GetAvailableAgentRunsQuery request, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<AgentAvailableRun>>.Success(await service.GetAvailableRunsAsync(cancellationToken));
}

public sealed class GetAgentRunPlanQueryHandler(IAgentRunService service) : IRequestHandler<GetAgentRunPlanQuery, Result<AgentRunPlan>>
{
    public Task<Result<AgentRunPlan>> Handle(GetAgentRunPlanQuery request, CancellationToken cancellationToken) =>
        service.GetPlanAsync(request.RunId, request.Lease, cancellationToken);
}
