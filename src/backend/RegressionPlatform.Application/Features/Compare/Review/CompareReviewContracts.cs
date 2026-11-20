using System.Text.Json;

namespace RegressionPlatform.Application.Features.Compare.Review;

// Normalized, paged payloads for reviewing a compare (built for AI clients over MCP).
// Conventions: camelCase JSON, values keep their JSON type (Old/New are real JSON, not strings),
// OldType/NewType = string | number | boolean | object | array | null | missing,
// long values are cut to a preview and flagged Truncated.

/// <summary>Paging info shared by every review list: HasNextPage tells the caller to request NextPageNumber.</summary>
public sealed record ReviewPageInfo(
    int PageNumber,
    int PageSize,
    int ReturnedItems,
    int TotalItems,
    int TotalPages,
    bool HasNextPage,
    int? NextPageNumber
);

/// <summary>One page of items plus its paging info.</summary>
public sealed record ReviewPage<T>(IReadOnlyList<T> Items, ReviewPageInfo Page);

public sealed record ReviewRunRef(long Id, string Title);

public sealed record ReviewApiRef(int Id, string? Name, string? Method, string? Endpoint);

/// <summary>Per-API counts for a compare, plus how many distinct change patterns (and breaking ones) it has.</summary>
public sealed record ReviewApiOverview(
    ReviewApiRef Api,
    int RequestCount,
    int UnchangedCount,
    int ChangedCount,
    int AddedCount,
    int RemovedCount,
    int FailedCount,
    int PatternCount,
    int BreakingPatternCount
);

/// <summary>Headline of a finished compare with a page of its APIs (most affected first).</summary>
public sealed record CompareOverviewResponse(
    long CompareId,
    ReviewRunRef RunA,
    ReviewRunRef RunB,
    string BaselineMode,
    bool IgnoreOrder,
    int TotalRequests,
    int UnchangedCount,
    int ChangedCount,
    int AddedCount,
    int RemovedCount,
    int FailedCount,
    int TotalPatterns,
    IReadOnlyDictionary<string, int> PatternsByChangeType,
    int FailureGroups,
    ReviewPage<ReviewApiOverview> Apis
);

/// <summary>A distinct old → new value transition inside a pattern, with how often it occurs.</summary>
public sealed record ReviewTransition(
    JsonElement? Old,
    JsonElement? New,
    string OldType,
    string NewType,
    int Count,
    IReadOnlyList<long> SampleRequestIds,
    bool Truncated
);

/// <summary>
/// One distinct change pattern = API + change type + path (array indexes normalized to [*]),
/// aggregated over every request. Transitions holds a preview; list_pattern_transitions pages all of them.
/// </summary>
public sealed record ReviewPattern(
    string PatternId,
    ReviewApiRef Api,
    string ChangeType,
    string Severity,
    string Path,
    int Occurrences,
    int RequestCount,
    int DistinctTransitions,
    IReadOnlyList<int> AlsoInApiIds,
    IReadOnlyList<ReviewTransition> Transitions,
    bool HasMoreTransitions
);

/// <summary>All distinct transitions of one pattern, paged.</summary>
public sealed record PatternTransitionsResponse(
    long CompareId,
    string PatternId,
    ReviewApiRef Api,
    string ChangeType,
    string Severity,
    string Path,
    ReviewPage<ReviewTransition> Transitions
);

/// <summary>One field-level difference of a single request.</summary>
public sealed record ReviewDiffEntry(
    string Path,
    string ChangeType,
    string Severity,
    JsonElement? Old,
    JsonElement? New,
    string OldType,
    string NewType,
    bool Truncated
);

/// <summary>The field-level diff of one request, paged.</summary>
public sealed record RequestDiffEntriesResponse(long CompareId, long RequestId, ReviewApiRef Api, ReviewPage<ReviewDiffEntry> Entries);

/// <summary>Failed requests grouped by API + status codes + error messages (identical failures collapse).</summary>
public sealed record ReviewFailureGroup(
    ReviewApiRef Api,
    int? StatusCodeA,
    int? StatusCodeB,
    string? ErrorMessageA,
    string? ErrorMessageB,
    int Count,
    IReadOnlyList<long> SampleRequestIds
);

/// <summary>A failed request of a compare with both runs' status / error (column order matches the SQL).</summary>
public sealed record CompareFailureRow(
    long RequestId,
    int ApiId,
    string? ApiName,
    string? Method,
    string? Endpoint,
    int? StatusCodeA,
    int? StatusCodeB,
    string? ErrorMessageA,
    string? ErrorMessageB
);
