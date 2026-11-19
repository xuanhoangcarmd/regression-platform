using MediatR;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Runs.Commands.RerunRun;

/// <summary>
/// Re-runs a finished run (Completed / Failed / Cancelled) from scratch: optionally applies new
/// settings (same fields as editing a Pending run), discards its captured responses, resets its
/// status + counts and queues it for background execution again.
/// </summary>
/// <param name="Settings">New settings to apply first; null = keep the run's current settings.</param>
public sealed record RerunRunCommand(string ProjectCode, long RunId, RerunRunSettings? Settings = null) : IRequest<Result>;

/// <summary>Run settings applied by a re-run. Empty <paramref name="ApiIds"/> = all of the dataset's APIs.</summary>
public sealed record RerunRunSettings(
    int DatasetId,
    string Title,
    string Sprint,
    string? Description,
    string Environment,
    string RunType,
    int? RequestLimitPerApi,
    IReadOnlyList<int> ApiIds,
    int MaxParallelApis = 1,
    int MaxParallelRequestsPerApi = 1,
    /// <summary>Language override for the configuration's language header; null/empty = use the configured value.</summary>
    string? Language = null
);
