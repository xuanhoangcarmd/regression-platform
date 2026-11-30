using RegressionPlatform.Application.Features.Agent.Contracts;

namespace RegressionPlatform.API.Contracts;

/// <summary>Claim body: the machine the agent runs on (shown on the web next to the agent name).</summary>
public sealed record ClaimAgentRunRequest(string MachineName);

/// <summary>A batch of executed calls (at most 200).</summary>
public sealed record SubmitAgentResponsesRequest(IReadOnlyList<AgentResponseItem> Items);
