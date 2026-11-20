using System.Text.Json;
using MediatR;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator.Queries.GeneratePayload;

/// <summary>
/// Generates a raw payload with the Payload V6 Generator service from <paramref name="Request"/>
/// (GenerateRawPayloadRequest JSON; omitted fields use the service defaults) and returns page 1.
/// Read-only for this system: nothing is stored in the database; the payload is kept in memory for paging.
/// </summary>
public sealed record GeneratePayloadQuery(JsonElement Request, int PageSize = PayloadPaging.DefaultPageSize)
    : IRequest<Result<PayloadPageResponse>>;
