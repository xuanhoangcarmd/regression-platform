using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace RegressionPlatform.API.Agent;

/// <summary>
/// Guards <c>/api/agent</c>: a valid <c>X-Agent-Token</c> is required (its configured name is stored for the
/// controller), and every call except <c>/api/agent/info</c> must come from an agent whose <c>X-Agent-Version</c>
/// is at least <see cref="AgentOptions.MinVersion"/> (426 Upgrade Required otherwise).
/// </summary>
public sealed class AgentAccessMiddleware(RequestDelegate next, IOptionsMonitor<AgentOptions> options, ILogger<AgentAccessMiddleware> logger)
{
    public const string AgentNameItem = "AgentName";
    public const string AgentVersionItem = "AgentVersion";

    public async Task InvokeAsync(HttpContext context)
    {
        var settings = options.CurrentValue;
        var token = context.Request.Headers["X-Agent-Token"].ToString().Trim();
        var match = token.Length == 0
            ? null
            : settings.Tokens.FirstOrDefault(entry => !string.IsNullOrWhiteSpace(entry.Token) && Matches(token, entry.Token));

        if (match is null)
        {
            logger.LogWarning("Rejected agent request from {RemoteIp}: missing or invalid token.", context.Connection.RemoteIpAddress);
            await Reject(context, StatusCodes.Status401Unauthorized, settings.Tokens.Count == 0
                ? "No agent tokens are configured on the server (Agent:Tokens)."
                : "Missing or invalid agent token (X-Agent-Token).");
            return;
        }

        var version = context.Request.Headers["X-Agent-Version"].ToString().Trim();
        var isInfo = context.Request.Path.StartsWithSegments("/api/agent/info", StringComparison.OrdinalIgnoreCase);
        if (!isInfo && !IsAtLeast(version, settings.MinVersion))
        {
            await Reject(context, StatusCodes.Status426UpgradeRequired,
                $"This agent ({(version.Length == 0 ? "unknown version" : version)}) is too old; version {settings.MinVersion} or newer is required. Download the latest agent.");
            return;
        }

        context.Items[AgentNameItem] = string.IsNullOrWhiteSpace(match.Name) ? "agent" : match.Name.Trim();
        context.Items[AgentVersionItem] = version;
        await next(context);
    }

    private static Task Reject(HttpContext context, int status, string message)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new { status, detail = message });
    }

    private static bool Matches(string provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));

    private static bool IsAtLeast(string version, string minimum) =>
        Version.TryParse(version, out var actual) && (!Version.TryParse(minimum, out var required) || actual >= required);
}
