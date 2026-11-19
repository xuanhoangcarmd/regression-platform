using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace RegressionPlatform.API.Mcp;

/// <summary>
/// Guards the MCP endpoint: with <see cref="McpOptions.ApiKey"/> set, every request must carry it
/// (<c>X-Api-Key</c> or <c>Authorization: Bearer</c>); without a key, only loopback callers are allowed.
/// </summary>
public sealed class McpAccessMiddleware(RequestDelegate next, IOptions<McpOptions> options, ILogger<McpAccessMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var apiKey = options.Value.ApiKey;
        var allowed = string.IsNullOrWhiteSpace(apiKey)
            ? IsLoopback(context)
            : KeyMatches(ReadKey(context.Request), apiKey);

        if (!allowed)
        {
            logger.LogWarning("Rejected MCP request from {RemoteIp}.", context.Connection.RemoteIpAddress);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new
            {
                error = string.IsNullOrWhiteSpace(apiKey)
                    ? "MCP is only reachable from this machine until Mcp:ApiKey is configured."
                    : "Missing or invalid MCP API key (send X-Api-Key or Authorization: Bearer).",
            });
            return;
        }

        await next(context);
    }

    private static bool IsLoopback(HttpContext context)
    {
        var remote = context.Connection.RemoteIpAddress;
        return remote is null || IPAddress.IsLoopback(remote);
    }

    private static string? ReadKey(HttpRequest request)
    {
        if (request.Headers.TryGetValue("X-Api-Key", out var header) && !string.IsNullOrWhiteSpace(header))
        {
            return header.ToString().Trim();
        }

        var authorization = request.Headers.Authorization.ToString();
        return authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? authorization["Bearer ".Length..].Trim()
            : null;
    }

    /// <summary>Constant-time comparison so the key can't be guessed by timing.</summary>
    private static bool KeyMatches(string? provided, string expected) =>
        provided is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
}
