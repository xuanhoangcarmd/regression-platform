using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace RegressionPlatform.Application.Features.PayloadGenerator;

/// <summary>
/// Keeps generated payloads in <see cref="IMemoryCache"/> for a few minutes behind an unguessable token,
/// so a client can hand the user a link instead of transferring the (large) payload itself.
/// </summary>
public static class PayloadStore
{
    /// <summary>How long a generated payload can be opened by its link.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private static string CacheKey(string token) => $"payload-gen:{token}";

    public static GeneratedPayloadResponse Save(IMemoryCache cache, GeneratedPayload generated, JsonElement request)
    {
        // 128 random bits, URL-safe: the token is the only thing protecting the payload link.
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var stored = new GeneratedPayloadResponse(
            token,
            generated.Payload,
            generated.Payload.Length,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(generated.Payload))).ToLowerInvariant(),
            DateTime.UtcNow.Add(Lifetime),
            request.Clone(),
            generated.Warnings
        );
        cache.Set(CacheKey(token), stored, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime });
        return stored;
    }

    public static GeneratedPayloadResponse? Find(IMemoryCache cache, string token) =>
        cache.TryGetValue(CacheKey(token.Trim().ToLowerInvariant()), out GeneratedPayloadResponse? stored) ? stored : null;
}
