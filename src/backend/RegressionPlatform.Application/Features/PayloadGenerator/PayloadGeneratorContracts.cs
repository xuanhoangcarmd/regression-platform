using System.Text.Json;
using RegressionPlatform.Application.Features.Compare.Review;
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
/// One page of a generated payload. The payload is cut into character chunks: concatenate the chunks of
/// pages 1..totalPages in order to rebuild it (check with totalLength / sha256). Page counts are in
/// characters: page.totalItems = payload length, page.returnedItems = characters in this chunk.
/// </summary>
public sealed record PayloadPageResponse(
    string PayloadId,
    string Encoding,
    int TotalLength,
    string Sha256,
    DateTime ExpiresAtUtc,
    JsonElement? Request,
    JsonElement? Warnings,
    string Chunk,
    ReviewPageInfo Page
);

/// <summary>A generated payload kept in memory so its pages can be fetched one by one.</summary>
public sealed record StoredPayload(string PayloadId, string Payload, string Sha256, JsonElement Request, JsonElement? Warnings, DateTime ExpiresAtUtc);
