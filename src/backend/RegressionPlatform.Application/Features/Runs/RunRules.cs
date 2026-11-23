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

    /// <summary>Max length of the sprint (Run.Sprint is NVARCHAR(100)). Stored exactly as typed (trimmed).</summary>
    public const int SprintMaxLength = 100;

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
