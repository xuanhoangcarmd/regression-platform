namespace RegressionPlatform.API.Contracts;

/// <summary>Request body for generating (or regenerating) a report from a Completed compare.</summary>
public sealed record GenerateReportRequest(long CompareId);

/// <summary>Request body for the "Ask AI about this report" box.</summary>
public sealed record AskReportAiQuestionRequest(string Question);

/// <summary>
/// Form fields of <c>POST /api/reports/{id}/email</c> (multipart/form-data). <c>To</c> / <c>Cc</c> hold
/// addresses separated by comma, semicolon or whitespace; <c>Attachments</c> are the exported report files.
/// </summary>
public sealed class SendReportEmailRequest
{
    public string To { get; init; } = string.Empty;
    public string? Cc { get; init; }
    public string Subject { get; init; } = string.Empty;
    /// <summary>Plain-text message (the text/plain part; also the HTML fallback when <see cref="HtmlBody"/> is empty).</summary>
    public string Body { get; init; } = string.Empty;

    /// <summary>The message rendered by the UI as the HTML email (title band, headings, bold, links). Optional.</summary>
    public string? HtmlBody { get; init; }
    public List<IFormFile>? Attachments { get; init; }
}
