using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using RegressionPlatform.Application.Features.Compare.Review;

namespace RegressionPlatform.Application.Features.PayloadGenerator;

/// <summary>Keeps generated payloads in <see cref="IMemoryCache"/> and slices them into pages.</summary>
public static class PayloadPaging
{
    public const int DefaultPageSize = 20_000;
    public const int MaxPageSize = 50_000;

    /// <summary>How long a generated payload can be paged before it must be generated again.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private static string CacheKey(string payloadId) => $"payload-gen:{payloadId}";

    public static StoredPayload Store(IMemoryCache cache, GeneratedPayload generated, JsonElement request)
    {
        var stored = new StoredPayload(
            Guid.NewGuid().ToString("N"),
            generated.Payload,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(generated.Payload))).ToLowerInvariant(),
            request.Clone(),
            generated.Warnings,
            DateTime.UtcNow.Add(Lifetime)
        );
        cache.Set(CacheKey(stored.PayloadId), stored, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime });
        return stored;
    }

    public static StoredPayload? Find(IMemoryCache cache, string payloadId) =>
        cache.TryGetValue(CacheKey(payloadId.Trim()), out StoredPayload? stored) ? stored : null;

    /// <summary>
    /// Page <paramref name="pageNumber"/> (1-based) of <paramref name="pageSize"/> characters. The request
    /// echo and warnings are only on page 1 (it does not change between pages).
    /// </summary>
    public static PayloadPageResponse Page(StoredPayload stored, int pageNumber, int pageSize)
    {
        var total = stored.Payload.Length;
        var totalPages = total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSize);
        var start = Math.Min((pageNumber - 1) * pageSize, total);
        var chunk = stored.Payload.Substring(start, Math.Min(pageSize, total - start));
        var hasNext = pageNumber < totalPages;

        return new PayloadPageResponse(
            stored.PayloadId,
            "base64",
            total,
            stored.Sha256,
            stored.ExpiresAtUtc,
            pageNumber == 1 ? stored.Request : null,
            pageNumber == 1 ? stored.Warnings : null,
            chunk,
            new ReviewPageInfo(pageNumber, pageSize, chunk.Length, total, totalPages, hasNext, hasNext ? pageNumber + 1 : null)
        );
    }
}
