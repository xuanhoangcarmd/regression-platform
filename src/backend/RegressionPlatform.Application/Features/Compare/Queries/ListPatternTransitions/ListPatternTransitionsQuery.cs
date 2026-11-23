using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.ListPatternTransitions;

/// <summary>Every distinct old → new transition of one change pattern (most frequent first), paged.</summary>
public sealed record ListPatternTransitionsQuery(string ProjectCode, long CompareId, string PatternId, int PageNumber = 1, int PageSize = 20)
    : IRequest<Result<PatternTransitionsResponse>>;
