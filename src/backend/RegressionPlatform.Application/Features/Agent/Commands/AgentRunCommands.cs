using FluentValidation;
using MediatR;
using RegressionPlatform.Application.Features.Agent.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Agent.Commands;

/// <summary>Claims a run for the agent (Pending / Queued / Failed / Cancelled).</summary>
public sealed record ClaimAgentRunCommand(long RunId, string AgentName, string MachineName) : IRequest<Result<AgentClaimResponse>>;

/// <summary>Stores a batch of executed calls for a run the agent owns.</summary>
public sealed record SubmitAgentResponsesCommand(long RunId, string Lease, IReadOnlyList<AgentResponseItem> Items)
    : IRequest<Result<AgentSubmitResponse>>;

/// <summary>Keeps the agent's ownership alive; reports whether it still owns the run.</summary>
public sealed record AgentHeartbeatCommand(long RunId, string Lease) : IRequest<Result<AgentHeartbeatResponse>>;

/// <summary>Finishes the run (totals computed from stored responses).</summary>
public sealed record CompleteAgentRunCommand(long RunId, string Lease) : IRequest<Result>;

/// <summary>Stops the run from the agent (Cancelled; responses kept).</summary>
public sealed record StopAgentRunCommand(long RunId, string Lease) : IRequest<Result>;

public sealed class ClaimAgentRunCommandValidator : AbstractValidator<ClaimAgentRunCommand>
{
    public ClaimAgentRunCommandValidator()
    {
        RuleFor(x => x.RunId).GreaterThan(0);
        RuleFor(x => x.MachineName).NotEmpty().MaximumLength(100);
    }
}

public sealed class SubmitAgentResponsesCommandValidator : AbstractValidator<SubmitAgentResponsesCommand>
{
    /// <summary>Bounded batches keep each request small and retries cheap.</summary>
    public const int MaxBatchSize = 200;

    public SubmitAgentResponsesCommandValidator()
    {
        RuleFor(x => x.RunId).GreaterThan(0);
        RuleFor(x => x.Lease).NotEmpty();
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxBatchSize)
            .WithMessage($"Send at most {MaxBatchSize} responses per batch.");
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.RequestId).GreaterThan(0);
            item.RuleFor(i => i.DurationMs).GreaterThanOrEqualTo(0);
            item.RuleFor(i => i.StatusCode).InclusiveBetween(100, 599).When(i => i.StatusCode.HasValue);
        });
    }
}

public sealed class ClaimAgentRunCommandHandler(IAgentRunService service)
    : IRequestHandler<ClaimAgentRunCommand, Result<AgentClaimResponse>>
{
    public Task<Result<AgentClaimResponse>> Handle(ClaimAgentRunCommand request, CancellationToken cancellationToken) =>
        service.ClaimAsync(request.RunId, request.AgentName, request.MachineName, cancellationToken);
}

public sealed class SubmitAgentResponsesCommandHandler(IAgentRunService service)
    : IRequestHandler<SubmitAgentResponsesCommand, Result<AgentSubmitResponse>>
{
    public Task<Result<AgentSubmitResponse>> Handle(SubmitAgentResponsesCommand request, CancellationToken cancellationToken) =>
        service.SubmitResponsesAsync(request.RunId, request.Lease, request.Items, cancellationToken);
}

public sealed class AgentHeartbeatCommandHandler(IAgentRunService service)
    : IRequestHandler<AgentHeartbeatCommand, Result<AgentHeartbeatResponse>>
{
    public async Task<Result<AgentHeartbeatResponse>> Handle(AgentHeartbeatCommand request, CancellationToken cancellationToken) =>
        Result<AgentHeartbeatResponse>.Success(await service.HeartbeatAsync(request.RunId, request.Lease, cancellationToken));
}

public sealed class CompleteAgentRunCommandHandler(IAgentRunService service) : IRequestHandler<CompleteAgentRunCommand, Result>
{
    public Task<Result> Handle(CompleteAgentRunCommand request, CancellationToken cancellationToken) =>
        service.CompleteAsync(request.RunId, request.Lease, cancellationToken);
}

public sealed class StopAgentRunCommandHandler(IAgentRunService service) : IRequestHandler<StopAgentRunCommand, Result>
{
    public Task<Result> Handle(StopAgentRunCommand request, CancellationToken cancellationToken) =>
        service.StopAsync(request.RunId, request.Lease, cancellationToken);
}
