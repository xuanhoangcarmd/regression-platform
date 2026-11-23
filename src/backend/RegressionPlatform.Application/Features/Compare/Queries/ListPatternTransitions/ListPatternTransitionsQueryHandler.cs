using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListPatternTransitions;

public sealed class ListPatternTransitionsQueryHandler(ICompareReviewIndexProvider provider)
    : IRequestHandler<ListPatternTransitionsQuery, Result<PatternTransitionsResponse>>
{
    public async Task<Result<PatternTransitionsResponse>> Handle(ListPatternTransitionsQuery request, CancellationToken cancellationToken)
    {
        var indexResult = await provider.GetIndexAsync(request.ProjectCode, request.CompareId, cancellationToken);
        if (!indexResult.IsSuccess)
        {
            return ReviewResults.Forward<PatternTransitionsResponse>(indexResult);
        }

        if (!indexResult.Value!.PatternsById.TryGetValue(request.PatternId.Trim(), out var entry))
        {
            return Result<PatternTransitionsResponse>.NotFound(
                new Error("Pattern.NotFound", $"Pattern '{request.PatternId}' does not exist in compare {request.CompareId}.")
            );
        }

        var pattern = entry.Pattern;
        return Result<PatternTransitionsResponse>.Success(
            new PatternTransitionsResponse(
                request.CompareId,
                pattern.PatternId,
                pattern.Api,
                pattern.ChangeType,
                pattern.Severity,
                pattern.Path,
                ReviewValues.Page(entry.AllTransitions, request.PageNumber, request.PageSize)
            )
        );
    }
}
