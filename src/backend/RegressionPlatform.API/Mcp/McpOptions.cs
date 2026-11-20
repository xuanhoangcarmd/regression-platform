namespace RegressionPlatform.API.Mcp;

/// <summary>
/// Settings for the MCP endpoint (<c>/mcp</c>), bound from the <c>Mcp</c> config section.
/// Lets an AI client (Claude Code, Claude Desktop, VS Code…) drive the platform by chat:
/// create / start / continue runs, compares and reports instead of clicking through the web UI.
/// </summary>
public sealed class McpOptions
{
    public const string SectionName = "Mcp";

    /// <summary>Expose the MCP endpoint at all. Default true.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Shared secret clients must send (<c>X-Api-Key: …</c> or <c>Authorization: Bearer …</c>).
    /// Empty = no key, but then only requests from this machine (loopback) are accepted — so a
    /// deployed server must set a key before anyone can reach <c>/mcp</c>.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Allow tools that change data (create / start / stop / continue / re-run runs, create + start
    /// compares, generate reports). False = read-only tools only. Default true.
    /// </summary>
    public bool AllowWrite { get; set; } = true;

    /// <summary>
    /// Base URL of the web UI, used to build links tools hand to the user (e.g. a generated payload page).
    /// Default the local dev UI.
    /// </summary>
    public string WebBaseUrl { get; set; } = "http://localhost:4200";
}
