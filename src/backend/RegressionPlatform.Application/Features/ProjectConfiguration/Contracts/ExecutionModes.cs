namespace RegressionPlatform.Application.Features.ProjectConfiguration.Contracts;

/// <summary>Who executes an environment's runs (ProjectConfiguration.ExecutionMode).</summary>
public static class ExecutionModes
{
    /// <summary>The platform's background worker (default).</summary>
    public const string Server = "Server";

    /// <summary>An Execution Agent on an allowed machine; the server worker never runs these.</summary>
    public const string Agent = "Agent";

    public static readonly IReadOnlyList<string> All = [Server, Agent];

    /// <summary>Normalizes user input to a known mode (case-insensitive); unknown / empty = Server.</summary>
    public static string Normalize(string? value) =>
        string.Equals(value?.Trim(), Agent, StringComparison.OrdinalIgnoreCase) ? Agent : Server;
}
