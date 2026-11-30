namespace RegressionPlatform.API.Agent;

/// <summary>
/// Execution Agent access, bound from the <c>Agent</c> config section. Each agent (person or machine) gets its
/// own token; the name is shown on the web as who is running a run. Keep tokens out of source control.
/// </summary>
public sealed class AgentOptions
{
    public const string SectionName = "Agent";

    /// <summary>Accepted agent tokens. Empty = the agent API refuses every call.</summary>
    public List<AgentTokenOptions> Tokens { get; set; } = [];

    /// <summary>Oldest agent version allowed to execute runs (e.g. "1.0.0"); older agents are told to update.</summary>
    public string MinVersion { get; set; } = "1.0.0";
}

/// <summary>One accepted agent token and the name it runs under.</summary>
public sealed class AgentTokenOptions
{
    public string Name { get; set; } = string.Empty;

    public string Token { get; set; } = string.Empty;
}
