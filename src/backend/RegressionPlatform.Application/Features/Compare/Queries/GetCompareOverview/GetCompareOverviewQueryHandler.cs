using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.GetCompareOverview;

public sealed class GetCompareOverviewQueryHandler(ICompareReviewIndexProvider provider)
    : IRequestHandler<GetCompareOverviewQuery, Result<CompareOverviewResponse>>
{
    public async Task<Result<CompareOverviewResponse>> Handle(GetCompareOverviewQuery request, CancellationToken cancellationToken)
    {
        var indexResult = await provider.GetIndexAsync(request.ProjectCode, request.CompareId, cancellationToken);
        if (!indexResult.IsSuccess)
        {
            return ReviewResults.Forward<CompareOverviewResponse>(indexResult);
        }

        var index = indexResult.Value!;
        var summary = index.Summary;
        var byChangeType = index.Patterns
            .GroupBy(entry => entry.Pattern.ChangeType)
            .OrderBy(group => ReviewValues.SeverityRank(group.Key))
            .ToDictionary(group => group.Key, group => group.Count());

        return Result<CompareOverviewResponse>.Success(
            new CompareOverviewResponse(
                summary.Id,
                new ReviewRunRef(summary.RunAId, summary.RunATitle),
                new ReviewRunRef(summary.RunBId, summary.RunBTitle),
                summary.BaselineMode,
                summary.IgnoreOrder,
                summary.TotalRequest ?? 0,
                summary.UnchangedCount ?? 0,
                summary.ChangedCount ?? 0,
                summary.AddedCount ?? 0,
                summary.RemovedCount ?? 0,
                summary.FailedCount ?? 0,
                index.Patterns.Count,
                byChangeType,
                index.Failures.Count,
                ReviewValues.Page(index.Apis, request.PageNumber, request.PageSize)
            )
        );
    }
}
