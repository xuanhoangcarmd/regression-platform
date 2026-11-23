using System.Text.Json;
using System.Text.Json.Nodes;
using RegressionPlatform.Application.Features.Compare.Contracts;

namespace RegressionPlatform.Application.Features.Compare.Review;

/// <summary>A pattern with ALL of its distinct transitions (most frequent first).</summary>
public sealed record ReviewPatternEntry(ReviewPattern Pattern, IReadOnlyList<ReviewTransition> AllTransitions);

/// <summary>
/// Everything needed to page through a finished compare without re-reading the database: per-API
/// counts, every distinct change pattern (most serious first) and grouped failures. Built once per
/// compare result and cached — a finished compare result never changes.
/// </summary>
public sealed class CompareReviewIndex
{
    public required CompareSummaryResponse Summary { get; init; }
    public required IReadOnlyList<ReviewApiOverview> Apis { get; init; }
    public required IReadOnlyList<ReviewPatternEntry> Patterns { get; init; }
    public required IReadOnlyDictionary<string, ReviewPatternEntry> PatternsById { get; init; }
    public required IReadOnlyList<ReviewFailureGroup> Failures { get; init; }
}

/// <summary>Pure builder of <see cref="CompareReviewIndex"/> (no IO).</summary>
public static class CompareReviewIndexBuilder
{
    /// <summary>Transitions shown inline on each pattern; the rest are paged by list_pattern_transitions.</summary>
    public const int PreviewTransitions = 3;

    private const int SampleRequestIds = 3;

    public static CompareReviewIndex Build(
        CompareSummaryResponse summary,
        IReadOnlyList<CompareApiStatistic> apiStatistics,
        IReadOnlyList<CompareRequestDiff> diffs,
        IReadOnlyList<CompareFailureRow> failures
    )
    {
        var patterns = BuildPatterns(diffs);

        var patternCounts = patterns
            .GroupBy(entry => entry.Pattern.Api.Id)
            .ToDictionary(
                group => group.Key,
                group => (Total: group.Count(), Breaking: group.Count(entry => entry.Pattern.Severity == "Breaking"))
            );

        var apis = apiStatistics
            .Select(stat =>
            {
                patternCounts.TryGetValue(stat.ApiId, out var counts);
                return new ReviewApiOverview(
                    new ReviewApiRef(stat.ApiId, stat.ApiName, stat.Method, stat.Endpoint),
                    stat.RequestCount,
                    stat.UnchangedCount,
                    stat.ChangedCount,
                    stat.AddedCount,
                    stat.RemovedCount,
                    stat.FailedCount,
                    counts.Total,
                    counts.Breaking
                );
            })
            .OrderByDescending(api => api.BreakingPatternCount)
            .ThenByDescending(api => api.ChangedCount + api.AddedCount + api.RemovedCount + api.FailedCount)
            .ThenBy(api => api.Api.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new CompareReviewIndex
        {
            Summary = summary,
            Apis = apis,
            Patterns = patterns,
            PatternsById = patterns.ToDictionary(entry => entry.Pattern.PatternId, StringComparer.Ordinal),
            Failures = GroupFailures(failures),
        };
    }

    public static string PatternId(int apiId, string changeType, string path) => $"{apiId}|{changeType}|{path}";

    private static List<ReviewPatternEntry> BuildPatterns(IReadOnlyList<CompareRequestDiff> diffs)
    {
        var accumulators = new Dictionary<(int ApiId, string ChangeType, string Path), PatternAccumulator>();

        foreach (var diff in diffs)
        {
            foreach (var entry in ParseEntries(diff.DiffJson))
            {
                var changeType = entry["changeType"]?.GetValue<string>() ?? "Unknown";
                var path = ReviewValues.NormalizePath(entry["path"]?.GetValue<string>() ?? "$");
                var key = (diff.ApiId, changeType, path);
                if (!accumulators.TryGetValue(key, out var accumulator))
                {
                    accumulator = new PatternAccumulator(new ReviewApiRef(diff.ApiId, diff.ApiName, diff.Method, diff.Endpoint));
                    accumulators[key] = accumulator;
                }

                var old = ReviewValues.Prepare(entry["old"], missing: changeType == "FieldAdded");
                var @new = ReviewValues.Prepare(entry["new"], missing: changeType == "FieldRemoved");
                accumulator.Add(diff.RequestId, old, @new);
            }
        }

        // Same (changeType, path) seen in other APIs → cross-reference so a reviewer sees the spread.
        var apisBySignature = accumulators.Keys
            .GroupBy(key => (key.ChangeType, key.Path))
            .ToDictionary(group => group.Key, group => group.Select(key => key.ApiId).Distinct().OrderBy(id => id).ToList());

        return accumulators
            .Select(pair =>
            {
                var (apiId, changeType, path) = pair.Key;
                var transitions = pair.Value.Transitions();
                var pattern = new ReviewPattern(
                    PatternId(apiId, changeType, path),
                    pair.Value.Api,
                    changeType,
                    ReviewValues.Severity(changeType),
                    path,
                    pair.Value.Occurrences,
                    pair.Value.RequestCount,
                    transitions.Count,
                    apisBySignature[(changeType, path)].Where(id => id != apiId).ToList(),
                    transitions.Take(PreviewTransitions).ToList(),
                    transitions.Count > PreviewTransitions
                );
                return new ReviewPatternEntry(pattern, transitions);
            })
            .OrderBy(entry => ReviewValues.SeverityRank(entry.Pattern.ChangeType))
            .ThenByDescending(entry => entry.Pattern.Occurrences)
            .ThenBy(entry => entry.Pattern.Api.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.Pattern.Api.Id)
            .ThenBy(entry => entry.Pattern.Path, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Entries of a stored DiffJson array; malformed JSON yields nothing.</summary>
    public static IEnumerable<JsonObject> ParseEntries(string? diffJson)
    {
        if (string.IsNullOrWhiteSpace(diffJson))
        {
            return [];
        }
        try
        {
            return (JsonNode.Parse(diffJson) as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static List<ReviewFailureGroup> GroupFailures(IReadOnlyList<CompareFailureRow> failures) =>
        failures
            .GroupBy(row => (
                row.ApiId,
                row.StatusCodeA,
                row.StatusCodeB,
                ErrorA: ReviewValues.Cut(row.ErrorMessageA),
                ErrorB: ReviewValues.Cut(row.ErrorMessageB)
            ))
            .Select(group =>
            {
                var first = group.First();
                return new ReviewFailureGroup(
                    new ReviewApiRef(first.ApiId, first.ApiName, first.Method, first.Endpoint),
                    group.Key.StatusCodeA,
                    group.Key.StatusCodeB,
                    group.Key.ErrorA,
                    group.Key.ErrorB,
                    group.Count(),
                    group.Select(row => row.RequestId).OrderBy(id => id).Take(SampleRequestIds).ToList()
                );
            })
            .OrderByDescending(group => group.Count)
            .ThenBy(group => group.Api.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private sealed class PatternAccumulator(ReviewApiRef api)
    {
        private readonly HashSet<long> requestIds = [];
        private readonly Dictionary<(string Old, string New), TransitionAccumulator> transitions = [];

        public ReviewApiRef Api { get; } = api;
        public int Occurrences { get; private set; }
        public int RequestCount => requestIds.Count;

        public void Add(long requestId, ReviewValues.PreparedValue old, ReviewValues.PreparedValue @new)
        {
            Occurrences++;
            requestIds.Add(requestId);
            var key = (old.Key, @new.Key);
            if (!transitions.TryGetValue(key, out var transition))
            {
                transition = new TransitionAccumulator(old, @new);
                transitions[key] = transition;
            }
            transition.Add(requestId);
        }

        public List<ReviewTransition> Transitions() =>
            transitions.Values
                .OrderByDescending(transition => transition.Count)
                .ThenBy(transition => transition.FirstRequestId)
                .Select(transition => transition.ToTransition())
                .ToList();
    }

    private sealed class TransitionAccumulator(ReviewValues.PreparedValue old, ReviewValues.PreparedValue @new)
    {
        private readonly List<long> samples = [];

        public int Count { get; private set; }
        public long FirstRequestId => samples.Count > 0 ? samples[0] : long.MaxValue;

        public void Add(long requestId)
        {
            Count++;
            if (samples.Count < SampleRequestIds && !samples.Contains(requestId))
            {
                samples.Add(requestId);
            }
        }

        public ReviewTransition ToTransition() =>
            new(old.Value, @new.Value, old.Type, @new.Type, Count, samples.ToList(), old.Truncated || @new.Truncated);
    }
}
