using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace RegressionPlatform.API.Middleware;

/// <summary>
/// Converts unhandled exceptions into an RFC 7807 ProblemDetails (500) and logs them.
/// Wired via AddExceptionHandler + UseExceptionHandler. Controllers stay free of try/catch.
/// In Development the response also names the exception (type + message, no stack trace) so a failing
/// call can be diagnosed from the client (e.g. an MCP client) without reading the server log.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger
) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        logger.LogError(exception, "Unhandled exception processing {Path}", httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        return await problemDetailsService.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "An unexpected error occurred.",
                    Detail = environment.IsDevelopment() ? Describe(exception) : null,
                },
            }
        );
    }

    /// <summary>"Type: message" for the exception and its inner exceptions (Development only).</summary>
    private static string Describe(Exception exception)
    {
        var parts = new List<string>();
        for (var current = exception; current is not null && parts.Count < 4; current = current.InnerException)
        {
            parts.Add($"{current.GetType().Name}: {current.Message}");
        }
        return string.Join(" --> ", parts);
    }
}
