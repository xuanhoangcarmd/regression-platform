using Microsoft.Extensions.Caching.Memory;
using RegressionPlatform.Application.Features.Compare.Contracts;
using RegressionPlatform.Application.Features.Projects;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Compare.Review;

/// <summary>Resolves a compare of a project and serves its (cached) review index.</summary>
public interface ICompareReviewIndexProvider
{
    /// <summary>The compare's header if it belongs to the project (NotFound otherwise).</summary>
    Task<Result<CompareSummaryResponse>> GetCompareAsync(string projectCode, long compareId, CancellationToken cancellationToken);

    /// <summary>The review index of a finished compare (NotFound / Conflict when not available yet).</summary>
    Task<Result<CompareReviewIndex>> GetIndexAsync(string projectCode, long compareId, CancellationToken cancellationToken);
}

/// <summary>
/// Builds the review index once per compare result and keeps it in <see cref="IMemoryCache"/>, so an AI
/// paging through thousands of diffs does not re-parse every CompareDetail.DiffJson on each call.
/// Safe to cache: a finished compare result is immutable (re-comparing creates a new result id).
/// </summary>
public sealed class CompareReviewIndexProvider(
    ICompareRepository repository,
    IProjectRepository projectRepository,
    IMemoryCache cache
) : ICompareReviewIndexProvider
{
    private static readonly TimeSpan SlidingExpiration = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan AbsoluteExpiration = TimeSpan.FromMinutes(30);

    public async Task<Result<CompareSummaryResponse>> GetCompareAsync(
        string projectCode,
        long compareId,
        CancellationToken cancellationToken
    )
    {
        var projectId = await projectRepository.GetIdByCodeAsync(projectCode, cancellationToken);
        if (projectId is null)
        {
            return Result<CompareSummaryResponse>.NotFound(new Error("Project.NotFound", $"Project '{projectCode}' does not exist."));
        }

        var summary = await repository.GetSummaryAsync(compareId, cancellationToken);
        return summary is null || summary.ProjectId != projectId.Value
            ? Result<CompareSummaryResponse>.NotFound(new Error("Compare.NotFound", $"Compare {compareId} does not exist in the project."))
            : Result<CompareSummaryResponse>.Success(summary);
    }

    public async Task<Result<CompareReviewIndex>> GetIndexAsync(string projectCode, long compareId, CancellationToken cancellationToken)
    {
        var compare = await GetCompareAsync(projectCode, compareId, cancellationToken);
        if (!compare.IsSuccess)
        {
            return ReviewResults.Forward<CompareReviewIndex>(compare);
        }

        var summary = compare.Value!;
        if (summary.CompareResultId is not long resultId)
        {
            return Result<CompareReviewIndex>.Conflict(
                new Error("Compare.NotCompleted", $"Compare {compareId} has no result yet (status {summary.Status}).")
            );
        }

        var cacheKey = $"compare-review:{compareId}:{resultId}";
        if (cache.TryGetValue(cacheKey, out CompareReviewIndex? cached) && cached is not null)
        {
            return Result<CompareReviewIndex>.Success(cached);
        }

        var apiStatistics = await repository.GetApiStatisticsAsync(resultId, cancellationToken);
        var diffs = await repository.GetDiffsAsync(resultId, cancellationToken);
        var failures = await repository.GetFailuresAsync(resultId, summary.RunAId, summary.RunBId, cancellationToken);
        var index = CompareReviewIndexBuilder.Build(summary, apiStatistics, diffs, failures);

        cache.Set(
            cacheKey,
            index,
            new MemoryCacheEntryOptions { SlidingExpiration = SlidingExpiration, AbsoluteExpirationRelativeToNow = AbsoluteExpiration }
        );
        return Result<CompareReviewIndex>.Success(index);
    }
}
