using MediatR;
using RegressionPlatform.Application.Features.Agent.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Agent.Queries;

/// <summary>Runs currently waiting for an Execution Agent.</summary>
public sealed record GetWaitingAgentRunsQuery : IRequest<Result<IReadOnlyList<AgentWaitingRun>>>;

/// <summary>The prepared calls of a run the agent owns (only requests without a stored response).</summary>
public sealed record GetAgentRunPlanQuery(long RunId, string Lease) : IRequest<Result<AgentRunPlan>>;

public sealed class GetWaitingAgentRunsQueryHandler(IAgentRunService service)
    : IRequestHandler<GetWaitingAgentRunsQuery, Result<IReadOnlyList<AgentWaitingRun>>>
{
    public async Task<Result<IReadOnlyList<AgentWaitingRun>>> Handle(GetWaitingAgentRunsQuery request, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<AgentWaitingRun>>.Success(await service.GetWaitingRunsAsync(cancellationToken));
}

public sealed class GetAgentRunPlanQueryHandler(IAgentRunService service) : IRequestHandler<GetAgentRunPlanQuery, Result<AgentRunPlan>>
{
    public Task<Result<AgentRunPlan>> Handle(GetAgentRunPlanQuery request, CancellationToken cancellationToken) =>
        service.GetPlanAsync(request.RunId, request.Lease, cancellationToken);
}
