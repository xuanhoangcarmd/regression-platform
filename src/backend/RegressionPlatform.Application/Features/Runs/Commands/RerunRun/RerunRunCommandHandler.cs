using MediatR;
using RegressionPlatform.Application.Features.Datasets;
using RegressionPlatform.Application.Features.ProjectConfiguration;
using RegressionPlatform.Application.Features.Projects;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Runs.Commands.RerunRun;

public sealed class RerunRunCommandHandler(
    IRunRepository runRepository,
    IProjectRepository projectRepository,
    IDatasetRepository datasetRepository,
    IProjectConfigurationRepository configurationRepository,
    IRunExecutionQueue executionQueue
) : IRequestHandler<RerunRunCommand, Result>
{
    public async Task<Result> Handle(RerunRunCommand request, CancellationToken cancellationToken)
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

        // A compare reads this run's stored responses; replacing them would silently change its history.
        if (await runRepository.HasCompareAsync(request.RunId, cancellationToken))
        {
            return Result.Conflict(new Error(
                "Run.HasCompare",
                "This run is used in one or more comparisons and cannot be re-run. Delete those comparisons first, or create a new run."
            ));
        }

        // Optional new settings (same rules as editing): the dataset must belong to this project and be active.
        IReadOnlyList<int>? apiIds = null;
        if (request.Settings is { } settings)
        {
            var dataset = await datasetRepository.GetEntityAsync(settings.DatasetId, cancellationToken);
            if (dataset is null || dataset.ProjectId != projectId.Value)
            {
                return Result.NotFound(new Error("Dataset.NotFound", $"Dataset {settings.DatasetId} was not found in this project."));
            }
            if (!dataset.IsActive)
            {
                return Result.Conflict(new Error("Dataset.Inactive", "This dataset is inactive and cannot be run."));
            }
            if (await RunRules.CheckApiIdsAsync(datasetRepository, settings.DatasetId, settings.ApiIds, cancellationToken) is { } apiError)
            {
                return Result.ValidationFailure([apiError]);
            }

            run.DatasetId = settings.DatasetId;
            run.Title = settings.Title.Trim();
            run.Sprint = RunRules.ComposeSprint(settings.Sprint, run.Sprint);
            run.Language = string.IsNullOrWhiteSpace(settings.Language) ? null : settings.Language.Trim();
            run.Description = string.IsNullOrWhiteSpace(settings.Description) ? null : settings.Description.Trim();
            run.Environment = settings.Environment;
            run.RunType = settings.RunType;
            run.RequestLimitPerApi = settings.RequestLimitPerApi;
            run.MaxParallelApis = settings.MaxParallelApis;
            run.MaxParallelRequestsPerApi = settings.MaxParallelRequestsPerApi;
            apiIds = settings.ApiIds;
        }

        // Fail fast instead of queuing a run the worker would only mark Failed.
        if (await RunRules.CheckEnvironmentConfiguredAsync(configurationRepository, projectId.Value, run.Environment, cancellationToken) is { } envError)
        {
            return Result.Conflict(envError);
        }

        // Atomically Completed/Failed/Cancelled → Queued (+ settings applied, old responses removed).
        // False = it is still Pending/Queued/Running, or another re-run already claimed it.
        var reset = await runRepository.ResetForRerunAsync(request.RunId, apiIds is null ? null : run, apiIds, cancellationToken);
        if (!reset)
        {
            return Result.Conflict(new Error(
                "Run.NotFinished",
                "Only a Completed, Failed or Cancelled run can be re-run."
            ));
        }

        await executionQueue.EnqueueAsync(request.RunId, cancellationToken);
        return Result.Success();
    }
}
