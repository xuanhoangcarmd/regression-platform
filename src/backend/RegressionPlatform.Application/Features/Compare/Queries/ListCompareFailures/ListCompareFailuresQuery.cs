using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListCompareFailures;

/// <summary>Failed requests of a finished compare, grouped by API + status codes + errors (largest group first), paged.</summary>
public sealed record ListCompareFailuresQuery(string ProjectCode, long CompareId, int? ApiId = null, int PageNumber = 1, int PageSize = 20)
    : IRequest<Result<ReviewPage<ReviewFailureGroup>>>;
