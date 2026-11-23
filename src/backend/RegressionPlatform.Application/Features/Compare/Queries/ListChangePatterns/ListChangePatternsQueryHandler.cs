using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListChangePatterns;

public sealed class ListChangePatternsQueryHandler(ICompareReviewIndexProvider provider)
    : IRequestHandler<ListChangePatternsQuery, Result<ReviewPage<ReviewPattern>>>
{
    public async Task<Result<ReviewPage<ReviewPattern>>> Handle(ListChangePatternsQuery request, CancellationToken cancellationToken)
    {
        var indexResult = await provider.GetIndexAsync(request.ProjectCode, request.CompareId, cancellationToken);
        if (!indexResult.IsSuccess)
        {
            return ReviewResults.Forward<ReviewPage<ReviewPattern>>(indexResult);
        }

        var path = request.PathContains?.Trim();
        var patterns = indexResult.Value!.Patterns
            .Select(entry => entry.Pattern)
            .Where(pattern => request.ApiId is null || pattern.Api.Id == request.ApiId)
            .Where(pattern => string.IsNullOrWhiteSpace(request.ChangeType)
                || string.Equals(pattern.ChangeType, request.ChangeType.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(pattern => string.IsNullOrWhiteSpace(request.Severity)
                || string.Equals(pattern.Severity, request.Severity.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(pattern => string.IsNullOrEmpty(path) || pattern.Path.Contains(path, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Result<ReviewPage<ReviewPattern>>.Success(ReviewValues.Page(patterns, request.PageNumber, request.PageSize));
    }
}
