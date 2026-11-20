using MediatR;
using RegressionPlatform.Application.Features.ProjectConfiguration;
using RegressionPlatform.Application.Features.Projects;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Runs.Commands.ResumeRun;

public sealed class ResumeRunCommandHandler(
    IRunRepository runRepository,
    IProjectRepository projectRepository,
    IProjectConfigurationRepository configurationRepository,
    IRunExecutionQueue executionQueue
) : IRequestHandler<ResumeRunCommand, Result>
{
    public async Task<Result> Handle(ResumeRunCommand request, CancellationToken cancellationToken)
    {
        var projectId = await projectRepository.GetIdByCodeAsync(request.ProjectCode, cancellationToken);
        if (projectId is null)
        {
            return Result.NotFound(new Error("Project.NotFound", $"Project '{request.ProjectCode}' does not exist."));
        }

        var run = await runRepository.GetEntityAsync(request.RunId, cancellationToken);
        if (run is null || run.ProjectId != projectId.Value)
        {
            return Result.NotFound(new Error("Run.NotFound", $"Run {request.RunId} does not exist in the project."));
        }

        // A compare reads this run's stored responses; adding more would silently change its history.
        if (await runRepository.HasCompareAsync(request.RunId, cancellationToken))
        {
            return Result.Conflict(new Error(
                "Run.HasCompare",
                "This run is used in one or more comparisons and cannot be continued. Delete those comparisons first, or create a new run."
            ));
        }

        // Fail fast instead of queuing a run the worker would only mark Failed.
        if (await RunRules.CheckEnvironmentConfiguredAsync(configurationRepository, projectId.Value, run.Environment, cancellationToken) is { } envError)
        {
            return Result.Conflict(envError);
        }

        // Atomically Failed/Cancelled → Queued (responses kept). False = any other status.
        if (!await runRepository.MarkResumedAsync(request.RunId, cancellationToken))
        {
            return Result.Conflict(new Error("Run.NotResumable", "Only a Failed or Cancelled run can be continued."));
        }

        await executionQueue.EnqueueAsync(request.RunId, cancellationToken);
        return Result.Success();
    }
}
