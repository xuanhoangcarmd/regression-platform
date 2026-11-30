using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using RegressionPlatform.API.Agent;
using RegressionPlatform.API.Contracts;
using RegressionPlatform.Application.Features.Agent.Commands;
using RegressionPlatform.Application.Features.Agent.Contracts;
using RegressionPlatform.Application.Features.Agent.Queries;

namespace RegressionPlatform.API.Controllers;

/// <summary>
/// API for the Execution Agent (desktop app on a machine allowed to reach STG / PROD). Every call needs
/// <c>X-Agent-Token</c> and <c>X-Agent-Version</c>; calls about a claimed run also need the claim's
/// <c>X-Agent-Lease</c>. Flow: available → claim → plan → responses (batches) + heartbeat → complete.
/// </summary>
[Route("api/agent")]
public sealed class AgentController(ISender sender, IOptionsMonitor<AgentOptions> options) : ApiControllerBase
{
    private string AgentName => HttpContext.Items[AgentAccessMiddleware.AgentNameItem] as string ?? "agent";

    private string Lease => Request.Headers["X-Agent-Lease"].ToString().Trim();

    /// <summary>Who the token belongs to and the minimum agent version (call it at start-up).</summary>
    [HttpGet("info")]
    [ProducesResponseType(typeof(AgentInfoResponse), StatusCodes.Status200OK)]
    public IActionResult GetInfo() => Ok(new AgentInfoResponse(AgentName, options.CurrentValue.MinVersion, DateTime.UtcNow));

    /// <summary>Runs an agent can take: Pending / Queued, plus Failed / Cancelled of the last 14 days (continue). Newest first.</summary>
    [HttpGet("runs/available")]
    [ProducesResponseType(typeof(IReadOnlyList<AgentAvailableRun>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAvailableRuns(CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new GetAvailableAgentRunsQuery(), cancellationToken));

    /// <summary>
    /// Takes a run (Pending = start it here, Queued = take it before the server, Failed / Cancelled = continue it).
    /// Returns the lease to send as <c>X-Agent-Lease</c> afterwards. 409 when it is Running / Completed.
    /// </summary>
    [HttpPost("runs/{id:long}/claim")]
    [ProducesResponseType(typeof(AgentClaimResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Claim(long id, [FromBody] ClaimAgentRunRequest request, CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new ClaimAgentRunCommand(id, AgentName, request.MachineName), cancellationToken));

    /// <summary>The prepared calls still to execute (requests without a stored response) + parallelism.</summary>
    [HttpGet("runs/{id:long}/plan")]
    [ProducesResponseType(typeof(AgentRunPlan), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GetPlan(long id, CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new GetAgentRunPlanQuery(id, Lease), cancellationToken));

    /// <summary>Stores a batch of executed calls (≤ 200). Already-stored requests are skipped (safe to resend).</summary>
    [HttpPost("runs/{id:long}/responses")]
    // Full response bodies can be large; the agent also caps each batch by size.
    [RequestSizeLimit(256L * 1024 * 1024)]
    [ProducesResponseType(typeof(AgentSubmitResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SubmitResponses(long id, [FromBody] SubmitAgentResponsesRequest request, CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new SubmitAgentResponsesCommand(id, Lease, request.Items ?? []), cancellationToken));

    /// <summary>Keeps ownership alive (every ~20 s). <c>owned=false</c> = stopped / re-run / timed out: stop calling.</summary>
    [HttpPost("runs/{id:long}/heartbeat")]
    [ProducesResponseType(typeof(AgentHeartbeatResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Heartbeat(long id, CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new AgentHeartbeatCommand(id, Lease), cancellationToken));

    /// <summary>Finishes the run (totals from the stored responses). 409 when the agent no longer owns it.</summary>
    [HttpPost("runs/{id:long}/complete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Complete(long id, CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new CompleteAgentRunCommand(id, Lease), cancellationToken));

    /// <summary>Stops the run from the agent (Cancelled; stored responses kept, Continue can finish it).</summary>
    [HttpPost("runs/{id:long}/stop")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Stop(long id, CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new StopAgentRunCommand(id, Lease), cancellationToken));
}
