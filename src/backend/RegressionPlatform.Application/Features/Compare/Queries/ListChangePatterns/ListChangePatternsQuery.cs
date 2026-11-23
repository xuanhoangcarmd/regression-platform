using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListChangePatterns;

/// <summary>
/// Distinct change patterns of a finished compare, most serious first, paged. Optional filters:
/// API, change type, severity and a path substring.
/// </summary>
public sealed record ListChangePatternsQuery(
    string ProjectCode,
    long CompareId,
    int? ApiId = null,
    string? ChangeType = null,
    string? Severity = null,
    string? PathContains = null,
    int PageNumber = 1,
    int PageSize = 20
) : IRequest<Result<ReviewPage<ReviewPattern>>>;
