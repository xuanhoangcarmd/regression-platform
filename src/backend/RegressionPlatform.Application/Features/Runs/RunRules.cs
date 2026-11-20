using RegressionPlatform.Application.Features.Datasets;
using RegressionPlatform.Application.Features.ProjectConfiguration;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Runs;

/// <summary>
/// Business rules for run settings, shared by create / edit / re-run / start so every entry point
/// (web UI, REST API, MCP tools) enforces the same values the run form offers.
/// </summary>
public static class RunRules
{
    /// <summary>Allowed environments (match ProjectConfiguration.Environment).</summary>
    public static readonly IReadOnlyList<string> Environments = ["DEV", "STG", "PROD"];

    /// <summary>Allowed run types.</summary>
    public static readonly IReadOnlyList<string> RunTypes = ["Sprint", "Hotfix", "Smoke", "Regression"];

    /// <summary>Prefix the system puts in front of the sprint the user types ("4" → "Sprint 4").</summary>
    public const string SprintPrefix = "Sprint ";

    /// <summary>Max length of the typed sprint part (Run.Sprint is NVARCHAR(100), the prefix takes the rest).</summary>
    public const int SprintInputMaxLength = 90;

    /// <summary>
    /// Builds the stored sprint from what the user typed: "4" → "Sprint 4", "hotfix-1" → "Sprint hotfix-1".
    /// A leading "Sprint" the user typed anyway is not doubled. When the input equals the run's
    /// <paramref name="currentSprint"/> (an edit that left it untouched) the stored value is kept as is,
    /// so older sprints such as "SP-03" survive an edit or re-run.
    /// </summary>
    public static string ComposeSprint(string input, string? currentSprint = null)
    {
        var typed = input.Trim();
        if (currentSprint is not null && string.Equals(typed, currentSprint.Trim(), StringComparison.Ordinal))
        {
            return currentSprint.Trim();
        }

        if (typed.StartsWith(SprintPrefix, StringComparison.OrdinalIgnoreCase))
        {
            typed = typed[SprintPrefix.Length..].Trim();
        }
        return SprintPrefix + typed;
    }

    public static bool IsEnvironment(string? value) => value is not null && Environments.Contains(value, StringComparer.Ordinal);

    public static bool IsRunType(string? value) => value is not null && RunTypes.Contains(value, StringComparer.Ordinal);

    public static string EnvironmentMessage => $"Environment must be one of: {string.Join(", ", Environments)}.";

    public static string RunTypeMessage => $"Run type must be one of: {string.Join(", ", RunTypes)}.";

    /// <summary>
    /// Selected API ids must all belong to the run's dataset (empty = all APIs, always valid).
    /// Returns a validation error naming the foreign ids, or null when valid.
    /// </summary>
    public static async Task<Error?> CheckApiIdsAsync(
        IDatasetRepository datasetRepository,
        int datasetId,
        IReadOnlyList<int> apiIds,
        CancellationToken cancellationToken
    )
    {
        if (apiIds.Count == 0)
        {
            return null;
        }

        var datasetApiIds = (await datasetRepository.GetApisAsync(datasetId, cancellationToken)).Select(api => api.Id).ToHashSet();
        var foreign = apiIds.Distinct().Where(id => !datasetApiIds.Contains(id)).ToList();
        return foreign.Count == 0
            ? null
            : new Error("ApiIds", $"API id(s) {string.Join(", ", foreign)} do not belong to dataset {datasetId}.");
    }

    /// <summary>
    /// The project must have a Base URL configured for the run's environment before it can execute;
    /// otherwise the worker would only mark it Failed. Returns a conflict error, or null when ready.
    /// </summary>
    public static async Task<Error?> CheckEnvironmentConfiguredAsync(
        IProjectConfigurationRepository configurationRepository,
        int projectId,
        string environment,
        CancellationToken cancellationToken
    )
    {
        var configurations = await configurationRepository.GetConfigurationsAsync(projectId, cancellationToken);
        var configured = configurations.Any(configuration =>
            string.Equals(configuration.Environment, environment, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(configuration.BaseUrl)
        );
        return configured
            ? null
            : new Error(
                "Run.EnvironmentNotConfigured",
                $"This project has no Base URL configured for environment {environment}. Set it in Configurations first."
            );
    }
}
