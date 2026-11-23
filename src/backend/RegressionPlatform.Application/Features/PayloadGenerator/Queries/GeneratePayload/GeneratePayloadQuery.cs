using System.Text.Json;
using MediatR;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;

/// <summary>
/// Generates a raw payload with the Payload V6 Generator service from <paramref name="Request"/>
/// (GenerateRawPayloadRequest JSON; omitted fields use the service defaults). The payload is kept in
/// memory for a few minutes and only a ticket (token + facts) is returned — never the payload itself.
/// </summary>
public sealed record GeneratePayloadQuery(JsonElement Request) : IRequest<Result<GeneratedPayloadTicket>>;
