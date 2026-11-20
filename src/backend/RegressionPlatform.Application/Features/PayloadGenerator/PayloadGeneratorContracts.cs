using System.Text.Json;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.PayloadGenerator;

/// <summary>Client of the external Payload V6 Generator service. Implemented in Infrastructure.</summary>
public interface IPayloadGeneratorClient
{
    /// <summary>
    /// POSTs <paramref name="request"/> (a GenerateRawPayloadRequest JSON object, forwarded as is) to
    /// <c>/generate-raw-payload</c> and returns the generated payload (base64 text) and the service's warnings.
    /// </summary>
    Task<Result<GeneratedPayload>> GenerateRawPayloadAsync(JsonElement request, CancellationToken cancellationToken);
}

/// <summary>Generator output: the payload text and its warnings (JSON array, null when absent).</summary>
public sealed record GeneratedPayload(string Payload, JsonElement? Warnings);

/// <summary>
/// Result of generating a payload for a client that must NOT receive the payload itself (e.g. an AI over MCP):
/// a short-lived token to open it on the web page, plus small facts to confirm it matches the request.
/// </summary>
public sealed record GeneratedPayloadTicket(
    string Token,
    DateTime ExpiresAtUtc,
    int TotalLength,
    string Sha256,
    JsonElement Request,
    JsonElement? Warnings
);

/// <summary>A stored payload, read by the web page through its token.</summary>
public sealed record GeneratedPayloadResponse(
    string Token,
    string Payload,
    int TotalLength,
    string Sha256,
    DateTime ExpiresAtUtc,
    JsonElement Request,
    JsonElement? Warnings
);
