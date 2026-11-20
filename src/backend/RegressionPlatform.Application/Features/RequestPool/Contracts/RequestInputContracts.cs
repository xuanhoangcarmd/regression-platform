using System.Text.Json;
using RegressionPlatform.Application.Features.Compare.Review;

namespace RegressionPlatform.Application.Features.RequestPool.Contracts;

/// <summary>Filter / paging inputs for listing request inputs (repository level).</summary>
public sealed record RequestInputListParameters(
    int DatasetId,
    /// <summary>Only these APIs (a run's target APIs); null = all.</summary>
    IReadOnlyList<int>? ApiIds,
    int? ApiId,
    long? RequestId,
    string? Search,
    bool IncludeInactive,
    /// <summary>When set (and <see cref="OnlyExecuted"/>), only requests this run executed, with their result.</summary>
    long? RunId,
    bool OnlyExecuted,
    int PageNumber,
    int PageSize
);

/// <summary>Raw request input row (column order matches the SQL; Dapper binds positionally).</summary>
public sealed record RequestInputRow(
    long RequestId,
    int ApiId,
    string ApiName,
    string Method,
    string Endpoint,
    string Title,
    string? Description,
    string? HeadersJson,
    string? QueryStringJson,
    string? RequestBody,
    int Version,
    bool IsActive,
    bool HasRunResponse,
    int? StatusCode,
    int? DurationMs,
    string? ErrorMessage
);

/// <summary>What one run did with a request.</summary>
public sealed record RunRequestResult(string Status, int? StatusCode, int? DurationMs, string? ErrorMessage);

/// <summary>
/// One request's full input, normalized: headers and queryString as JSON objects, body as JSON when it
/// parses (bodyType 'json'), else raw text ('text'), or null ('none'). Long bodies are cut (bodyTruncated).
/// Query-string fields that match an {placeholder} in the endpoint fill that path segment instead.
/// </summary>
public sealed record RequestInputItem(
    long RequestId,
    ReviewApiRef Api,
    string Title,
    string? Description,
    int Version,
    bool IsActive,
    JsonElement? Headers,
    JsonElement? QueryString,
    JsonElement? Body,
    string BodyType,
    bool BodyTruncated,
    RunRequestResult? RunResult
);

/// <summary>A header the environment configuration sends with every request of a run.</summary>
public sealed record EnvironmentHeader(string Key, string? Value, bool IsSecret, bool IsLanguage);

/// <summary>Run context shared by every request in the page (listed once, not repeated per request).</summary>
public sealed record RunRequestContext(
    long RunId,
    string Title,
    string Status,
    string Environment,
    string? BaseUrl,
    string? LanguageOverride,
    IReadOnlyList<EnvironmentHeader> EnvironmentHeaders,
    string HeaderRule
);

/// <summary>A page of request inputs from a dataset or a run.</summary>
public sealed record RequestInputsResponse(
    string Scope,
    int DatasetId,
    RunRequestContext? Run,
    ReviewPage<RequestInputItem> Requests
);
