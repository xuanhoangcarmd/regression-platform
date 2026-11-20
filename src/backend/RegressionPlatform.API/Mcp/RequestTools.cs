using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.RequestPool.Contracts;
using RegressionPlatform.Application.Features.RequestPool.Queries.GetRequestInputs;

namespace RegressionPlatform.API.Mcp;

/// <summary>Read-only MCP tools to inspect request inputs (headers, query string, body) of a dataset or a run.</summary>
[McpServerToolType]
public sealed class RequestTools
{
    [McpServerTool(Name = "list_requests", ReadOnly = true)]
    [Description(
        "Lists the requests of a DATASET or a RUN (pass exactly one of datasetId / runId) with their full input: "
        + "API (name, method, endpoint), headers and queryString as JSON objects, body as JSON (bodyType json/text/none; long bodies cut, bodyTruncated). "
        + "For a run: only the requests it executed (or will execute, if not started) with runResult (Success / HttpError / Error / NotExecuted, "
        + "status code, duration, error), plus a run block listed once: environment, base URL, environment headers (secrets as ***), "
        + "language override and the rule for how headers combine. "
        + "Filter by apiId (from list_dataset_apis) or a title search. Paged: when page.hasNextPage is true, call again with pageNumber = page.nextPageNumber."
    )]
    public static async Task<RequestInputsResponse> ListRequests(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Dataset id (from list_datasets). Pass this OR runId.")] int? datasetId = null,
        [Description("Run id (from list_runs). Pass this OR datasetId.")] long? runId = null,
        [Description("Only requests of this API id. Optional.")] int? apiId = null,
        [Description("Case-insensitive search on request title / description. Optional.")] string? search = null,
        [Description("Dataset scope only: also list inactive requests (default false).")] bool includeInactive = false,
        [Description("Page, 1-based (default 1).")] int pageNumber = 1,
        [Description("Requests per page (default 20, max 100).")] int pageSize = 20,
        [Description("Max characters of each body before it is cut (default 5000, 100–100000).")] int maxBodyChars = 5000,
        CancellationToken cancellationToken = default
    ) =>
        McpToolSupport.Unwrap(
            await sender.Send(
                new GetRequestInputsQuery(projectCode, datasetId, runId, apiId, null, search, includeInactive, pageNumber, pageSize, maxBodyChars),
                cancellationToken
            )
        );

    [McpServerTool(Name = "get_request", ReadOnly = true)]
    [Description(
        "Gets ONE request's full input (headers, queryString, full body up to maxBodyChars) from a dataset or a run (pass exactly one of datasetId / runId). "
        + "With runId it also returns what that run did with it and the environment headers it sent. "
        + "Use request ids from list_requests, list_change_patterns sampleRequestIds or get_run_failures."
    )]
    public static async Task<RequestInputsResponse> GetRequest(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Request id.")] long requestId,
        [Description("Dataset id the request belongs to. Pass this OR runId.")] int? datasetId = null,
        [Description("Run id that executed the request. Pass this OR datasetId.")] long? runId = null,
        [Description("Max characters of the body before it is cut (default 50000, 100–100000).")] int maxBodyChars = 50_000,
        CancellationToken cancellationToken = default
    ) =>
        McpToolSupport.Unwrap(
            await sender.Send(
                new GetRequestInputsQuery(projectCode, datasetId, runId, null, requestId, null, true, 1, 1, maxBodyChars),
                cancellationToken
            )
        );
}
