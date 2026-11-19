using MediatR;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Runs.Commands.ResumeRun;

/// <summary>
/// Continues a Failed / Cancelled run: keeps its stored responses and queues it again; the executor
/// only runs the requests that have no response yet.
/// </summary>
public sealed record ResumeRunCommand(string ProjectCode, long RunId) : IRequest<Result>;
