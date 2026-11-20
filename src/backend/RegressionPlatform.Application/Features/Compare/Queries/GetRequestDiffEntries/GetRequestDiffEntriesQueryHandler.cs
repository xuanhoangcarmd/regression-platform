using MediatR;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Queries.GetRequestDiffEntries;

public sealed class GetRequestDiffEntriesQueryHandler(ICompareReviewIndexProvider provider, ICompareRepository repository)
    : IRequestHandler<GetRequestDiffEntriesQuery, Result<RequestDiffEntriesResponse>>
{
    public async Task<Result<RequestDiffEntriesResponse>> Handle(GetRequestDiffEntriesQuery request, CancellationToken cancellationToken)
    {
        var compare = await provider.GetCompareAsync(request.ProjectCode, request.CompareId, cancellationToken);
        if (!compare.IsSuccess)
        {
            return ReviewResults.Forward<RequestDiffEntriesResponse>(compare);
        }
        if (compare.Value!.CompareResultId is not long resultId)
        {
            return Result<RequestDiffEntriesResponse>.Conflict(
                new Error("Compare.NotCompleted", $"Compare {request.CompareId} has no result yet.")
            );
        }

        var diff = await repository.GetRequestDiffAsync(resultId, request.RequestId, cancellationToken);
        if (diff is null)
        {
            return Result<RequestDiffEntriesResponse>.NotFound(
                new Error("Request.NotFound", $"Request {request.RequestId} is not part of compare {request.CompareId}.")
            );
        }

        var path = request.PathContains?.Trim();
        var entries = CompareReviewIndexBuilder.ParseEntries(diff.DiffJson)
            .Select(entry =>
            {
                var changeType = entry["changeType"]?.GetValue<string>() ?? "Unknown";
                var old = ReviewValues.Prepare(entry["old"], missing: changeType == "FieldAdded");
                var @new = ReviewValues.Prepare(entry["new"], missing: changeType == "FieldRemoved");
                return new ReviewDiffEntry(
                    entry["path"]?.GetValue<string>() ?? "$",
                    changeType,
                    ReviewValues.Severity(changeType),
                    old.Value,
                    @new.Value,
                    old.Type,
                    @new.Type,
                    old.Truncated || @new.Truncated
                );
            })
            .Where(entry => string.IsNullOrEmpty(path) || entry.Path.Contains(path, StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => ReviewValues.SeverityRank(entry.ChangeType))
            .ThenBy(entry => entry.Path, StringComparer.Ordinal)
            .ToList();

        return Result<RequestDiffEntriesResponse>.Success(
            new RequestDiffEntriesResponse(
                request.CompareId,
                request.RequestId,
                new ReviewApiRef(diff.ApiId, diff.ApiName, diff.Method, diff.Endpoint),
                ReviewValues.Page(entries, request.PageNumber, request.PageSize)
            )
        );
    }
}
