using MediatR;
using Microsoft.AspNetCore.Mvc;
using RegressionPlatform.Application.Features.PayloadGenerator;
using RegressionPlatform.Application.Features.PayloadGenerator.Queries.GetGeneratedPayload;

namespace RegressionPlatform.API.Controllers;

/// <summary>
/// Generated payloads shared by link (e.g. produced by the MCP <c>generate_payload</c> tool). A payload is
/// kept in memory for a few minutes behind an unguessable token; the web page reads it from here.
/// </summary>
[Route("api/payloads")]
public sealed class PayloadsController(ISender sender) : ApiControllerBase
{
    /// <summary>A generated payload by its token (404 once it has expired).</summary>
    [HttpGet("{token}")]
    [ProducesResponseType(typeof(GeneratedPayloadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByToken(string token, CancellationToken cancellationToken) =>
        HandleResult(await sender.Send(new GetGeneratedPayloadQuery(token), cancellationToken));
}
