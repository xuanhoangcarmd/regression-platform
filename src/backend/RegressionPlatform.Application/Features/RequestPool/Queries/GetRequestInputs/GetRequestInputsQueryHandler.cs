using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Application.Features.Datasets;
using RegressionPlatform.Application.Features.ProjectConfiguration;
using RegressionPlatform.Application.Features.Projects;
using RegressionPlatform.Application.Features.RequestPool.Contracts;
using RegressionPlatform.Application.Features.Runs;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.RequestPool.Queries.GetRequestInputs;

public sealed class GetRequestInputsQueryHandler(
    IApiRequestRepository requestRepository,
    IProjectRepository projectRepository,
    IDatasetRepository datasetRepository,
    IRunRepository runRepository,
    IProjectConfigurationRepository configurationRepository
) : IRequestHandler<GetRequestInputsQuery, Result<RequestInputsResponse>>
{
    /// <summary>A run in these statuses has not executed anything yet → show the requests it will run.</summary>
    private static readonly HashSet<string> NotStartedStatuses = new(StringComparer.OrdinalIgnoreCase) { "Pending", "Queued" };

    public async Task<Result<RequestInputsResponse>> Handle(GetRequestInputsQuery request, CancellationToken cancellationToken)
    {
        var projectId = await projectRepository.GetIdByCodeAsync(request.ProjectCode, cancellationToken);
        if (projectId is null)
        {
            return Result<RequestInputsResponse>.NotFound(new Error("Project.NotFound", $"Project '{request.ProjectCode}' does not exist."));
        }

        int datasetId;
        IReadOnlyList<int>? apiIds = null;
        var onlyExecuted = false;
        RunRequestContext? runContext = null;

        if (request.RunId is long runId)
        {
            var run = await runRepository.GetEntityAsync(runId, cancellationToken);
            if (run is null || run.ProjectId != projectId.Value)
            {
                return Result<RequestInputsResponse>.NotFound(new Error("Run.NotFound", $"Run {runId} does not exist in the project."));
            }

            datasetId = run.DatasetId;
            var targetApis = await runRepository.GetApiIdsAsync(runId, cancellationToken);
            apiIds = targetApis.Count > 0 ? targetApis : null;
            onlyExecuted = !NotStartedStatuses.Contains(run.Status);

            var configurations = await configurationRepository.GetConfigurationsAsync(projectId.Value, cancellationToken);
            var configuration = configurations.FirstOrDefault(c => string.Equals(c.Environment, run.Environment, StringComparison.OrdinalIgnoreCase));
            runContext = new RunRequestContext(
                run.Id,
                run.Title,
                run.Status,
                run.Environment,
                configuration?.BaseUrl,
                run.Language,
                RequestInputMapper.EnvironmentHeaders(configuration),
                RequestInputMapper.HeaderRule
            );
        }
        else
        {
            datasetId = request.DatasetId!.Value;
            var dataset = await datasetRepository.GetEntityAsync(datasetId, cancellationToken);
            if (dataset is null || dataset.ProjectId != projectId.Value)
            {
                return Result<RequestInputsResponse>.NotFound(new Error("Dataset.NotFound", $"Dataset {datasetId} was not found in this project."));
            }
        }

        var page = await requestRepository.GetInputsPagedAsync(
            new RequestInputListParameters(
                datasetId,
                apiIds,
                request.ApiId,
                request.RequestId,
                request.Search,
                request.IncludeInactive,
                request.RunId,
                onlyExecuted,
                request.PageNumber,
                request.PageSize
            ),
            cancellationToken
        );

        if (request.RequestId is not null && page.TotalCount == 0)
        {
            return Result<RequestInputsResponse>.NotFound(
                new Error("Request.NotFound", $"Request {request.RequestId} is not part of this {(request.RunId is null ? "dataset" : "run")}.")
            );
        }

        var items = page.Items.Select(row => RequestInputMapper.ToItem(row, request.MaxBodyChars, runContext is not null)).ToList();
        var hasNext = request.PageNumber < page.TotalPages;
        var pageInfo = new ReviewPageInfo(
            request.PageNumber,
            request.PageSize,
            items.Count,
            page.TotalCount,
            page.TotalPages,
            hasNext,
            hasNext ? request.PageNumber + 1 : null
        );

        return Result<RequestInputsResponse>.Success(
            new RequestInputsResponse(runContext is null ? "dataset" : "run", datasetId, runContext, new ReviewPage<RequestInputItem>(items, pageInfo))
        );
    }
}
