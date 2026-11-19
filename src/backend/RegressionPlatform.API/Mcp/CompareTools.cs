using System.ComponentModel;
using MediatR;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using RegressionPlatform.Application.Features.Compare.Commands.CreateCompare;
using RegressionPlatform.Application.Features.Compare.Commands.StartCompare;
using RegressionPlatform.Application.Features.Compare.Queries.GetCompareById;
using RegressionPlatform.Application.Features.Compare.Queries.GetCompareChangeSummary;
using RegressionPlatform.Application.Features.Compare.Queries.GetCompares;
using RegressionPlatform.Application.Features.Report.Commands.GenerateReport;
using RegressionPlatform.Application.Features.Report.Queries.GetReportById;
using RegressionPlatform.Application.Features.Report.Queries.GetReports;

namespace RegressionPlatform.API.Mcp;

/// <summary>MCP tools for comparing two runs and turning a finished compare into a report.</summary>
[McpServerToolType]
public sealed class CompareTools
{
    private const int MaxListLimit = 200;

    [McpServerTool(Name = "list_compares", ReadOnly = true)]
    [Description("Lists a project's compares, newest first: id, run A / run B, status, progress and result id.")]
    public static async Task<object> ListCompares(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Max compares to return (default 20, max 200).")] int limit = 20,
        CancellationToken cancellationToken = default
    )
    {
        var compares = McpToolSupport.Unwrap(await sender.Send(new GetComparesQuery(projectCode), cancellationToken));
        return compares.Take(Math.Clamp(limit, 1, MaxListLimit)).ToList();
    }

    [McpServerTool(Name = "create_compare", Destructive = false)]
    [Description("Compares run A (baseline) with run B (current). Both runs must be Completed. Starts the compare right away by default. Follow it with get_compare.")]
    public static async Task<object> CreateCompare(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Baseline run id (the older / expected run).")] long runAId,
        [Description("Current run id (the new run).")] long runBId,
        [Description("Only these API ids; omit to compare all requests.")] int[]? apiIds = null,
        [Description("Baseline bodies for run A: 'Original' (default) or 'Expected' (uses edited expected responses).")] string? baselineMode = null,
        [Description("Ignore array order when diffing (default true).")] bool ignoreOrder = true,
        [Description("Start the compare immediately (default true).")] bool start = true,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        var created = McpToolSupport.Unwrap(
            await sender.Send(
                new CreateCompareCommand(projectCode, runAId, runBId, apiIds ?? [], baselineMode, ignoreOrder),
                cancellationToken
            )
        );
        if (start)
        {
            McpToolSupport.Ensure(await sender.Send(new StartCompareCommand(projectCode, created.Id), cancellationToken));
        }
        return new { compare = created, started = start };
    }

    [McpServerTool(Name = "get_compare", ReadOnly = true)]
    [Description("Gets one compare: status, progress, counts (unchanged / changed / added / removed / failed) and a summary of the changed fields once it has completed.")]
    public static async Task<object> GetCompare(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Compare id.")] long compareId,
        CancellationToken cancellationToken = default
    )
    {
        var summary = McpToolSupport.Unwrap(await sender.Send(new GetCompareByIdQuery(projectCode, compareId), cancellationToken));
        object? changes = null;
        if (string.Equals(summary.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            var changeSummary = await sender.Send(new GetCompareChangeSummaryQuery(projectCode, compareId), cancellationToken);
            changes = changeSummary.IsSuccess ? changeSummary.Value : null;
        }
        return new { compare = summary, changes };
    }

    [McpServerTool(Name = "generate_report", Destructive = false)]
    [Description("Generates (or refreshes) the report of a Completed compare. Returns the report summary with its id.")]
    public static async Task<object> GenerateReport(
        ISender sender,
        IOptions<McpOptions> options,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Compare id (must be Completed).")] long compareId,
        CancellationToken cancellationToken = default
    )
    {
        McpToolSupport.RequireWrite(options);
        return McpToolSupport.Unwrap(await sender.Send(new GenerateReportCommand(projectCode, compareId), cancellationToken));
    }

    [McpServerTool(Name = "list_reports", ReadOnly = true)]
    [Description("Lists a project's reports, newest first: id, compare, regression score, risk level, counts.")]
    public static async Task<object> ListReports(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Max reports to return (default 20, max 200).")] int limit = 20,
        CancellationToken cancellationToken = default
    )
    {
        var reports = McpToolSupport.Unwrap(await sender.Send(new GetReportsQuery(projectCode), cancellationToken));
        return reports.Take(Math.Clamp(limit, 1, MaxListLimit)).ToList();
    }

    [McpServerTool(Name = "get_report", ReadOnly = true)]
    [Description("Gets one report: regression score, risk level, counts and per-API results.")]
    public static async Task<object> GetReport(
        ISender sender,
        [Description("Project code, e.g. 'AAP'.")] string projectCode,
        [Description("Report id.")] long reportId,
        CancellationToken cancellationToken = default
    ) => McpToolSupport.Unwrap(await sender.Send(new GetReportByIdQuery(projectCode, reportId), cancellationToken));
}
