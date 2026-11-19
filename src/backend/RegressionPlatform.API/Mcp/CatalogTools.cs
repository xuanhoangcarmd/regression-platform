using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.Datasets.Queries.GetDatasetApis;
using RegressionPlatform.Application.Features.Datasets.Queries.GetDatasets;
using RegressionPlatform.Application.Features.Projects.Queries.GetProjects;

namespace RegressionPlatform.API.Mcp;

/// <summary>Read-only MCP tools to discover what can be run: projects, datasets and their APIs.</summary>
[McpServerToolType]
public sealed class CatalogTools
{
    [McpServerTool(Name = "list_projects", ReadOnly = true)]
    [Description("Lists the projects. Every other tool takes the project's Code (e.g. 'AAP') as projectCode.")]
    public static async Task<object> ListProjects(ISender sender, CancellationToken cancellationToken) =>
        McpToolSupport.Unwrap(await sender.Send(new GetProjectsQuery(), cancellationToken));

    [McpServerTool(Name = "list_datasets", ReadOnly = true)]
    [Description("Lists a project's datasets (id, name, active flag, request and API counts). A run executes one dataset; only active datasets can be run.")]
    public static async Task<object> ListDatasets(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Case-insensitive filter on the dataset name. Optional.")] string? search = null,
        CancellationToken cancellationToken = default
    )
    {
        var datasets = McpToolSupport.Unwrap(await sender.Send(new GetDatasetsQuery(projectCode), cancellationToken));
        return string.IsNullOrWhiteSpace(search)
            ? datasets
            : datasets.Where(dataset => dataset.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
    }

    [McpServerTool(Name = "list_dataset_apis", ReadOnly = true)]
    [Description("Lists the APIs in a dataset (id, name, method, endpoint, request count). Use the ids as apiIds to run only some APIs.")]
    public static async Task<object> ListDatasetApis(
        ISender sender,
        [Description("Dataset id (from list_datasets).")] int datasetId,
        CancellationToken cancellationToken = default
    ) => McpToolSupport.Unwrap(await sender.Send(new GetDatasetApisQuery(datasetId), cancellationToken));
}
