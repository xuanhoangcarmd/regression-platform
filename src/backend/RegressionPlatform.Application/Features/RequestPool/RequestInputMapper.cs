using System.Text.Json;
using RegressionPlatform.Application.Features.Compare.Review;
using RegressionPlatform.Application.Features.RequestPool.Contracts;
using DomainEntities = RegressionPlatform.Domain.Entities;

namespace RegressionPlatform.Application.Features.RequestPool;

/// <summary>Maps stored request inputs to the normalized, typed shape returned to API / AI clients.</summary>
public static class RequestInputMapper
{
    /// <summary>How the executor combines headers (see RunExecutor): documented once per response.</summary>
    public const string HeaderRule =
        "Sent headers = environmentHeaders, then each request's own headers override same-named ones; "
        + "when languageOverride is set it replaces the header marked isLanguage and a request header cannot override it. "
        + "Query-string fields matching an {placeholder} in the endpoint fill the path instead of the query string.";

    public static RequestInputItem ToItem(RequestInputRow row, int maxBodyChars, bool withRunResult)
    {
        var (body, bodyType, truncated) = Body(row.RequestBody, maxBodyChars);
        return new RequestInputItem(
            row.RequestId,
            new ReviewApiRef(row.ApiId, row.ApiName, row.Method, row.Endpoint),
            row.Title,
            row.Description,
            row.Version,
            row.IsActive,
            JsonOrText(row.HeadersJson),
            JsonOrText(row.QueryStringJson),
            body,
            bodyType,
            truncated,
            withRunResult ? RunResult(row) : null
        );
    }

    /// <summary>The environment's headers for a run; secret values are never returned.</summary>
    public static IReadOnlyList<EnvironmentHeader> EnvironmentHeaders(DomainEntities.ProjectConfiguration? configuration) =>
        configuration?.Headers
            .Where(header => !string.IsNullOrWhiteSpace(header.HeaderKey))
            .Select(header => new EnvironmentHeader(header.HeaderKey, header.IsSecret ? "***" : header.HeaderValue, header.IsSecret, header.IsLanguage))
            .ToList()
        ?? [];

    private static RunRequestResult RunResult(RequestInputRow row)
    {
        if (!row.HasRunResponse)
        {
            return new RunRequestResult("NotExecuted", null, null, null);
        }
        var status = row.ErrorMessage is not null || row.StatusCode is null
            ? "Error"
            : row.StatusCode >= 400 ? "HttpError" : "Success";
        return new RunRequestResult(status, row.StatusCode, row.DurationMs, ReviewValues.Cut(row.ErrorMessage));
    }

    /// <summary>Parsed JSON when the text is valid JSON, else the raw text as a JSON string; null when empty.</summary>
    private static JsonElement? JsonOrText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonSerializer.SerializeToElement(text);
        }
    }

    private static (JsonElement? Body, string Type, bool Truncated) Body(string? text, int maxChars)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (null, "none", false);
        }
        if (text.Length > maxChars)
        {
            // Cut text cannot be valid JSON any more: return it as a string preview.
            return (JsonSerializer.SerializeToElement(text[..maxChars] + "…"), IsJson(text) ? "json" : "text", true);
        }
        var element = JsonOrText(text);
        return (element, IsJson(text) ? "json" : "text", false);
    }

    private static bool IsJson(string text)
    {
        try
        {
            using var _ = JsonDocument.Parse(text);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
