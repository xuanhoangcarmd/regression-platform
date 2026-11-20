using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.GetCompareOverview;

/// <summary>Headline counts of a finished compare plus a page of its APIs (most affected first).</summary>
public sealed record GetCompareOverviewQuery(string ProjectCode, long CompareId, int PageNumber = 1, int PageSize = 50)
    : IRequest<Result<CompareOverviewResponse>>;
