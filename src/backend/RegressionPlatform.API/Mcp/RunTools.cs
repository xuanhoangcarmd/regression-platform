using System.ComponentModel;
using MediatR;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.Runs.Commands.CreateRun;
using RegressionPlatform.Application.Features.Runs.Commands.RerunRun;
using RegressionPlatform.Application.Features.Runs.Commands.ResumeRun;
using RegressionPlatform.Application.Features.Runs.Commands.StartRun;
using RegressionPlatform.Application.Features.Runs.Commands.StopRun;
using RegressionPlatform.Application.Features.Runs.Commands.UpdateRun;
using RegressionPlatform.Application.Features.Runs.Queries.GetRunById;
using RegressionPlatform.Application.Features.Runs.Queries.GetRunForEdit;
using RegressionPlatform.Application.Features.Runs.Queries.GetRunResponses;
using RegressionPlatform.Application.Features.Runs.Queries.GetRuns;
using RegressionPlatform.Application.Features.Runs.Queries.GetRunsProgress;
using RegressionPlatform.Application.Features.Runs;

namespace RegressionPlatform.API.Mcp;

/// <summary>
/// MCP tools for the run lifecycle — the same commands as the web UI (create, start, stop, continue,
/// re-run) plus status / failure lookups, so a user can drive runs by chatting with an AI client.
/// </summary>
[McpServerToolType]
public sealed class RunTools
{
    private const int MaxListLimit = 200;

    [McpServerTool(Name = "list_sprints", ReadOnly = true)]
    [Description("Lists the sprints that have runs in a project (newest activity first), with run counts per status and the latest run. Stored sprints look like 'Sprint 4'; when creating a run pass only the part after 'Sprint ' (e.g. '4').")]
    public static async Task<object> ListSprints(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        CancellationToken cancellationToken = default
    )
    {
        var runs = McpToolSupport.Unwrap(await sender.Send(new GetRunsQuery(projectCode), cancellationToken));
        return runs
            .GroupBy(run => string.IsNullOrWhiteSpace(run.Sprint) ? "(no sprint)" : run.Sprint.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => new
            {
                sprint = group.Key,
                runCount = group.Count(),
                byStatus = group.GroupBy(run => run.Status).ToDictionary(statusGroup => statusGroup.Key, statusGroup => statusGroup.Count()),
                latestRun = group.OrderByDescending(run => run.CreatedDate).Select(run => new { run.Id, run.Title, run.Status, run.CreatedDate }).First(),
            })
            .OrderByDescending(sprint => sprint.latestRun.CreatedDate)
            .ToList();
    }

    [McpServerTool(Name = "list_runs", ReadOnly = true)]
    [Description("Lists a project's runs, newest first: id, title, sprint, environment, status (Pending/Queued/Running/Completed/Failed/Cancelled), counts, live progress while running.")]
    public static async Task<object> ListRuns(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Only runs of this sprint (case-insensitive exact match on the stored value, e.g. 'Sprint 4'). Optional.")] string? sprint = null,
        [Description("Only runs with this status. Optional.")] string? status = null,
        [Description("Case-insensitive filter on the run title. Optional.")] string? search = null,
        [Description("Max runs to return (default 20, max 200).")] int limit = 20,
        CancellationToken cancellationToken = default
    )
    {
        var runs = McpToolSupport.Unwrap(await sender.Send(new GetRunsQuery(projectCode), cancellationToken));
        return runs
            .Where(run => string.IsNullOrWhiteSpace(sprint) || string.Equals(run.Sprint?.Trim(), sprint.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(run => string.IsNullOrWhiteSpace(status) || string.Equals(run.Status, status.Trim(), StringComparison.OrdinalIgnoreCase))
            .Where(run => string.IsNullOrWhiteSpace(search) || run.Title.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
            .Take(Math.Clamp(limit, 1, MaxListLimit))
            .ToList();
    }

    [McpServerTool(Name = "get_run", ReadOnly = true)]
    [Description("Gets one run: status, counts, timing, per-API statistics, and live progress (executed / total, %) while it is running. Poll this to follow a run.")]
    public static async Task<object> GetRun(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Run id.")] long runId,
        CancellationToken cancellationToken = default
    )
    {
        var detail = McpToolSupport.Unwrap(await sender.Send(new GetRunByIdQuery(projectCode, runId), cancellationToken));
        var progress = McpToolSupport.Unwrap(await sender.Send(new GetRunsProgressQuery(projectCode, [runId]), cancellationToken));
        return new { run = detail, progress = progress.FirstOrDefault() };
    }

    [McpServerTool(Name = "get_run_failures", ReadOnly = true)]
    [Description("Lists the failed requests of a run (HTTP >= 400, no status, or a connection error) with status code and error message — use it to explain why a run has failures.")]
    public static async Task<object> GetRunFailures(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Run id.")] long runId,
        [Description("Max failures to return (default 20, max 200).")] int limit = 20,
        CancellationToken cancellationToken = default
    )
    {
        var page = McpToolSupport.Unwrap(
            await sender.Send(
                new GetRunResponsesQuery(projectCode, runId, Status: "Failed", PageNumber: 1, PageSize: Math.Clamp(limit, 1, MaxListLimit)),
                cancellationToken
            )
        );
        return new { totalFailed = page.TotalCount, failures = page.Items };
    }

    [McpServerTool(Name = "create_run", Destructive = false)]
    [Description(
        "Creates a Pending run for a dataset (same rules as the web UI's Create Run form). "
        + "Before calling: pick the dataset with list_datasets, the API ids with list_dataset_apis, and the sprint with list_sprints. "
        + "Never invent a sprint, title or environment the user did not give or confirm; ask the user when it is not clear. "
        + "The run is left Pending unless start = true; start it only when the user asked to run it."
    )]
    public static async Task<object> CreateRun(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Dataset id to execute (from list_datasets; must be active).")] int datasetId,
        [Description("Run name, e.g. '[SP-04] TSB Count - en - dev'.")] string title,
        [Description("Sprint (required, max 90 chars): ONLY the part after 'Sprint', e.g. '4', '12' or 'hotfix-1'. The system prepends 'Sprint ' itself (stored as 'Sprint 4'). To reuse a sprint from list_sprints, drop its 'Sprint ' prefix. Ask the user when unsure.")] string sprint,
        [Description("Environment (required): DEV, STG or PROD. The project must have a Base URL configured for it before the run can start.")] string environment,
        [Description("Run type: Sprint, Hotfix, Smoke or Regression (default Sprint).")] string runType = "Sprint",
        [Description("Optional description.")] string? description = null,
        [Description("Max requests per API; omit to run all requests.")] int? requestLimitPerApi = null,
        [Description("Only these API ids (from list_dataset_apis); omit for all of the dataset's APIs.")] int[]? apiIds = null,
        [Description("APIs executed concurrently (default 1 = sequential).")] int maxParallelApis = 1,
        [Description("Requests per API executed concurrently (default 1). maxParallelApis × this must be <= 100.")] int maxParallelRequestsPerApi = 1,
        [Description("Language override (e.g. 'en', 'es') sent in the configuration header marked as language; omit to use the configured value.")] string? language = null,
        [Description("Start the run right after creating it (default false = leave it Pending, like the web UI).")] bool start = false,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        var created = McpToolSupport.Unwrap(
            await sender.Send(
                new CreateRunCommand(
                    projectCode,
                    datasetId,
                    title,
                    sprint,
                    description,
                    NormalizeEnvironment(environment),
                    NormalizeRunType(runType),
                    requestLimitPerApi,
                    apiIds ?? [],
                    maxParallelApis,
                    maxParallelRequestsPerApi,
                    language
                ),
                cancellationToken
            )
        );

        if (!start)
        {
            return new { run = created, started = false, startError = (string?)null };
        }

        // The run exists even if starting fails (e.g. environment not configured): report both.
        var startResult = await sender.Send(new StartRunCommand(projectCode, created.Id), cancellationToken);
        return startResult.IsSuccess
            ? new { run = created, started = true, startError = (string?)null }
            : new { run = created, started = false, startError = (string?)string.Join("; ", startResult.Errors.Select(error => error.Message)) };
    }

    [McpServerTool(Name = "update_run", Destructive = false)]
    [Description(
        "Edits a Pending run (same rules as the web UI's Edit Run form; only Pending runs can be edited). "
        + "Settings you pass replace the current ones; omitted settings are kept."
    )]
    public static async Task<object> UpdateRun(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Run id.")] long runId,
        [Description("New dataset id. Optional. When the run targets specific APIs, also pass apiIds from the new dataset (or [] for all).")] int? datasetId = null,
        [Description("New run name. Optional.")] string? title = null,
        [Description("New sprint: only the part after 'Sprint' (e.g. '5'); the system prepends 'Sprint '. Optional.")] string? sprint = null,
        [Description("New environment (DEV/STG/PROD). Optional.")] string? environment = null,
        [Description("New run type (Sprint/Hotfix/Smoke/Regression). Optional.")] string? runType = null,
        [Description("New description; empty string = clear it. Optional.")] string? description = null,
        [Description("New max requests per API; 0 = remove the limit. Optional.")] int? requestLimitPerApi = null,
        [Description("New API ids; empty array = all APIs. Optional.")] int[]? apiIds = null,
        [Description("New APIs-in-parallel. Optional.")] int? maxParallelApis = null,
        [Description("New requests-per-API-in-parallel. Optional.")] int? maxParallelRequestsPerApi = null,
        [Description("New language override; empty string = clear it (use the configured value). Optional.")] string? language = null,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        var current = McpToolSupport.Unwrap(await sender.Send(new GetRunForEditQuery(projectCode, runId), cancellationToken));
        var newDatasetId = datasetId ?? current.DatasetId;
        if (newDatasetId != current.DatasetId && apiIds is null && current.ApiIds.Count > 0)
        {
            throw new ModelContextProtocol.McpException("The run targets specific APIs of its current dataset; pass apiIds for the new dataset (or [] for all).");
        }

        return McpToolSupport.Unwrap(
            await sender.Send(
                new UpdateRunCommand(
                    projectCode,
                    runId,
                    newDatasetId,
                    title ?? current.Title,
                    sprint ?? current.Sprint ?? string.Empty,
                    description ?? current.Description,
                    NormalizeEnvironment(environment ?? current.Environment),
                    NormalizeRunType(runType ?? current.RunType),
                    requestLimitPerApi is null ? current.RequestLimitPerApi : requestLimitPerApi > 0 ? requestLimitPerApi : null,
                    apiIds ?? current.ApiIds,
                    maxParallelApis ?? current.MaxParallelApis,
                    maxParallelRequestsPerApi ?? current.MaxParallelRequestsPerApi,
                    language ?? current.Language
                ),
                cancellationToken
            )
        );
    }

    [McpServerTool(Name = "start_run", Destructive = false)]
    [Description("Starts a Pending run (queues it for execution).")]
    public static async Task<string> StartRun(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Run id.")] long runId,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        McpToolSupport.Ensure(await sender.Send(new StartRunCommand(projectCode, runId), cancellationToken));
        return $"Run {runId} queued. Use get_run to follow it.";
    }

    [McpServerTool(Name = "stop_run", Destructive = true)]
    [Description("Stops a Queued or Running run (it becomes Cancelled; stored responses are kept and it can be continued later with resume_run).")]
    public static async Task<string> StopRun(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Run id.")] long runId,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        McpToolSupport.Ensure(await sender.Send(new StopRunCommand(projectCode, runId), cancellationToken));
        return $"Run {runId} stopped (Cancelled).";
    }

    [McpServerTool(Name = "resume_run", Destructive = false)]
    [Description("Continues a Failed or Cancelled run from where it stopped: keeps its stored responses and executes only the requests without one.")]
    public static async Task<string> ResumeRun(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Run id.")] long runId,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        McpToolSupport.Ensure(await sender.Send(new ResumeRunCommand(projectCode, runId), cancellationToken));
        return $"Run {runId} queued to continue. Use get_run to follow it.";
    }

    [McpServerTool(Name = "rerun_run", Destructive = true)]
    [Description("Re-runs a Completed, Failed or Cancelled run from scratch. DELETES its current responses. Settings you pass override the run's current ones; omitted settings are kept. Not allowed when the run is used in a compare.")]
    public static async Task<string> RerunRun(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Run id.")] long runId,
        [Description("New dataset id. Optional.")] int? datasetId = null,
        [Description("New run name. Optional.")] string? title = null,
        [Description("New sprint: only the part after 'Sprint' (e.g. '5'); the system prepends 'Sprint '. Optional (required if the run has none yet).")] string? sprint = null,
        [Description("New environment (DEV/STG/PROD). Optional.")] string? environment = null,
        [Description("New run type (Sprint/Hotfix/Smoke/Regression). Optional.")] string? runType = null,
        [Description("New description. Optional.")] string? description = null,
        [Description("New max requests per API; 0 = remove the limit. Optional.")] int? requestLimitPerApi = null,
        [Description("New API ids; empty array = all APIs. Optional.")] int[]? apiIds = null,
        [Description("New APIs-in-parallel. Optional.")] int? maxParallelApis = null,
        [Description("New requests-per-API-in-parallel. Optional.")] int? maxParallelRequestsPerApi = null,
        [Description("New language override; empty string = clear it (use the configured value). Optional.")] string? language = null,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        var current = McpToolSupport.Unwrap(await sender.Send(new GetRunForEditQuery(projectCode, runId), cancellationToken));
        var settings = new RerunRunSettings(
            datasetId ?? current.DatasetId,
            title ?? current.Title,
            sprint ?? current.Sprint ?? throw new ModelContextProtocol.McpException("This run has no sprint yet — pass sprint."),
            description ?? current.Description,
            NormalizeEnvironment(environment ?? current.Environment),
            NormalizeRunType(runType ?? current.RunType),
            requestLimitPerApi is null ? current.RequestLimitPerApi : requestLimitPerApi > 0 ? requestLimitPerApi : null,
            apiIds ?? current.ApiIds,
            maxParallelApis ?? current.MaxParallelApis,
            maxParallelRequestsPerApi ?? current.MaxParallelRequestsPerApi,
            language ?? current.Language
        );
        McpToolSupport.Ensure(await sender.Send(new RerunRunCommand(projectCode, runId, settings), cancellationToken));
        return $"Run {runId} reset and queued to re-run. Use get_run to follow it.";
    }

    /// <summary>"dev" -> "DEV". Unknown values pass through so the validator reports the allowed set.</summary>
    private static string NormalizeEnvironment(string environment) => environment.Trim().ToUpperInvariant();

    /// <summary>"hotfix" -> "Hotfix" (the spelling the UI stores). Unknown values pass through to the validator.</summary>
    private static string NormalizeRunType(string runType) =>
        RunRules.RunTypes.FirstOrDefault(type => string.Equals(type, runType.Trim(), StringComparison.OrdinalIgnoreCase)) ?? runType.Trim();
}
