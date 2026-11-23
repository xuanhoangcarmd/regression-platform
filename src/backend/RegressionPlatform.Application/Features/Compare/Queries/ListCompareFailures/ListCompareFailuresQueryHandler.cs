using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListCompareFailures;

public sealed class ListCompareFailuresQueryHandler(ICompareReviewIndexProvider provider)
    : IRequestHandler<ListCompareFailuresQuery, Result<ReviewPage<ReviewFailureGroup>>>
{
    public async Task<Result<ReviewPage<ReviewFailureGroup>>> Handle(ListCompareFailuresQuery request, CancellationToken cancellationToken)
    {
        var indexResult = await provider.GetIndexAsync(request.ProjectCode, request.CompareId, cancellationToken);
        if (!indexResult.IsSuccess)
        {
            return ReviewResults.Forward<ReviewPage<ReviewFailureGroup>>(indexResult);
        }

        var groups = indexResult.Value!.Failures.Where(group => request.ApiId is null || group.Api.Id == request.ApiId).ToList();
        return Result<ReviewPage<ReviewFailureGroup>>.Success(ReviewValues.Page(groups, request.PageNumber, request.PageSize));
    }
}
