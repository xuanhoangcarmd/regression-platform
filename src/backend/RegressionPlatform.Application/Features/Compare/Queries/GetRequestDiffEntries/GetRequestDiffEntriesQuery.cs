using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.GetRequestDiffEntries;

/// <summary>The field-level differences of one request in a finished compare (optionally filtered by path), paged.</summary>
public sealed record GetRequestDiffEntriesQuery(
    string ProjectCode,
    long CompareId,
    long RequestId,
    string? PathContains = null,
    int PageNumber = 1,
    int PageSize = 50
) : IRequest<Result<RequestDiffEntriesResponse>>;
