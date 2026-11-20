using System.ComponentModel;
using MediatR;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.Compare.Queries.GetCompareOverview;
using RegressionPlatform.Application.Features.Compare.Queries.GetRequestDiffEntries;
using RegressionPlatform.Application.Features.Compare.Queries.ListChangePatterns;
using RegressionPlatform.Application.Features.Compare.Queries.ListCompareFailures;
using RegressionPlatform.Application.Features.Compare.Queries.ListPatternTransitions;
using RegressionPlatform.Application.Features.Compare.Review;

namespace RegressionPlatform.API.Mcp;

/// <summary>
/// Read-only MCP tools to review a finished compare without loading raw responses: identical changes
/// are collapsed into distinct patterns / transitions / failure groups, every list is paged
/// (page.hasNextPage + page.nextPageNumber) and values keep their JSON type.
/// Suggested flow: get_compare_overview → list_change_patterns (Breaking first) → list_pattern_transitions
/// / get_request_diff for evidence → list_compare_failures.
/// </summary>
[McpServerToolType]
public sealed class CompareReviewTools
{
    private const string PagingNote = " Paged: when page.hasNextPage is true, call again with pageNumber = page.nextPageNumber.";

    [McpServerTool(Name = "get_compare_overview", ReadOnly = true)]
    [Description(
        "Starting point to review a Completed compare: run A / run B, totals, number of distinct change patterns per change type, "
        + "failure group count, and a page of APIs (most affected first: breaking patterns, then changed requests) with per-API counts."
        + PagingNote
    )]
    public static async Task<CompareOverviewResponse> GetCompareOverview(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Compare id.")] long compareId,
        [Description("Page of APIs, 1-based (default 1).")] int pageNumber = 1,
        [Description("APIs per page (default 50, max 200).")] int pageSize = 50,
        CancellationToken cancellationToken = default
    ) => McpToolSupport.Unwrap(await sender.Send(new GetCompareOverviewQuery(projectCode, compareId, pageNumber, pageSize), cancellationToken));

    [McpServerTool(Name = "list_change_patterns", ReadOnly = true)]
    [Description(
        "Lists the DISTINCT changes of a Completed compare. A pattern = API + changeType + JSON path (array indexes as [*]) aggregated "
        + "over all requests, ordered most serious first (FieldRemoved, TypeChanged, FieldAdded, ValueChanged, OrderChanged), then by occurrences. "
        + "Each has occurrences, requestCount, distinctTransitions, alsoInApiIds (same change in other APIs) and up to 3 old→new transitions "
        + "(typed JSON values; oldType/newType include 'missing'). hasMoreTransitions = page the rest with list_pattern_transitions. "
        + "Judge each pattern per API: the same change can be expected in one API and a regression in another."
        + PagingNote
    )]
    public static async Task<ReviewPage<ReviewPattern>> ListChangePatterns(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Compare id.")] long compareId,
        [Description("Only this API id. Optional.")] int? apiId = null,
        [Description("Only this change type: FieldRemoved, TypeChanged, FieldAdded, ValueChanged or OrderChanged. Optional.")] string? changeType = null,
        [Description("Only this severity: Breaking (FieldRemoved/TypeChanged), Additive, Value or Order. Optional.")] string? severity = null,
        [Description("Only paths containing this text (case-insensitive), e.g. 'price'. Optional.")] string? pathContains = null,
        [Description("Page, 1-based (default 1).")] int pageNumber = 1,
        [Description("Patterns per page (default 20, max 50).")] int pageSize = 20,
        CancellationToken cancellationToken = default
    ) =>
        McpToolSupport.Unwrap(
            await sender.Send(
                new ListChangePatternsQuery(projectCode, compareId, apiId, changeType, severity, pathContains, pageNumber, pageSize),
                cancellationToken
            )
        );

    [McpServerTool(Name = "list_pattern_transitions", ReadOnly = true)]
    [Description(
        "Lists EVERY distinct old→new value transition of one change pattern (most frequent first) with its count and sample request ids — "
        + "use it to see all the different values a field changed between, not just the preview."
        + PagingNote
    )]
    public static async Task<PatternTransitionsResponse> ListPatternTransitions(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Compare id.")] long compareId,
        [Description("patternId from list_change_patterns.")] string patternId,
        [Description("Page, 1-based (default 1).")] int pageNumber = 1,
        [Description("Transitions per page (default 20, max 100).")] int pageSize = 20,
        CancellationToken cancellationToken = default
    ) =>
        McpToolSupport.Unwrap(
            await sender.Send(new ListPatternTransitionsQuery(projectCode, compareId, patternId, pageNumber, pageSize), cancellationToken)
        );

    [McpServerTool(Name = "get_request_diff", ReadOnly = true)]
    [Description(
        "Gets the field-level differences of ONE request in a compare (most serious first), optionally only paths containing a text — "
        + "evidence for a pattern via its sampleRequestIds. Returns only the changed fields, never the full response bodies."
        + PagingNote
    )]
    public static async Task<RequestDiffEntriesResponse> GetRequestDiff(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Compare id.")] long compareId,
        [Description("Request id (e.g. from sampleRequestIds).")] long requestId,
        [Description("Only paths containing this text (case-insensitive). Optional.")] string? pathContains = null,
        [Description("Page, 1-based (default 1).")] int pageNumber = 1,
        [Description("Entries per page (default 50, max 200).")] int pageSize = 50,
        CancellationToken cancellationToken = default
    ) =>
        McpToolSupport.Unwrap(
            await sender.Send(new GetRequestDiffEntriesQuery(projectCode, compareId, requestId, pathContains, pageNumber, pageSize), cancellationToken)
        );

    [McpServerTool(Name = "list_compare_failures", ReadOnly = true)]
    [Description(
        "Lists the failed requests of a compare grouped by API + status code A/B + error message A/B (identical failures collapse, largest group first), "
        + "with count and sample request ids."
        + PagingNote
    )]
    public static async Task<ReviewPage<ReviewFailureGroup>> ListCompareFailures(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Compare id.")] long compareId,
        [Description("Only this API id. Optional.")] int? apiId = null,
        [Description("Page, 1-based (default 1).")] int pageNumber = 1,
        [Description("Groups per page (default 20, max 100).")] int pageSize = 20,
        CancellationToken cancellationToken = default
    ) =>
        McpToolSupport.Unwrap(await sender.Send(new ListCompareFailuresQuery(projectCode, compareId, apiId, pageNumber, pageSize), cancellationToken));
}
