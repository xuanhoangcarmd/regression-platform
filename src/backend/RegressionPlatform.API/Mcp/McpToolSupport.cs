using Microsoft.Extensions.Options;
using ModelContextProtocol;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.API.Mcp;

/// <summary>Shared helpers for MCP tools: unwrap the Result pattern and enforce read-only mode.</summary>
internal static class McpToolSupport
{
    /// <summary>Success → the value; failure → an MCP tool error with the handler's messages.</summary>
    public static T Unwrap<T>(Result<T> result)
    {
        Ensure(result);
        return result.Value!;
    }

    /// <summary>Failure → an MCP tool error the client shows to the model (e.g. "Conflict: run is not Pending").</summary>
    public static void Ensure(Result result)
    {
        if (!result.IsSuccess)
        {
            var messages = result.Errors.Count > 0 ? string.Join("; ", result.Errors.Select(error => error.Message)) : "Request failed.";
            throw new McpException($"{result.Status}: {messages}");
        }
    }

    /// <summary>Blocks data-changing tools when <c>Mcp:AllowWrite</c> is false.</summary>
    public static void RequireWrite(IOptions<McpOptions> options)
    {
        if (!options.Value.AllowWrite)
        {
            throw new McpException("This MCP server is read-only (Mcp:AllowWrite = false). Use the web UI for this action.");
        }
    }
}
