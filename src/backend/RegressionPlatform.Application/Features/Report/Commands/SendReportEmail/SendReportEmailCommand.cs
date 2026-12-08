using MediatR;
using RegressionPlatform.Application.Abstractions;
using RegressionPlatform.Application.Features.Report.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Report.Commands.SendReportEmail;

/// <summary>
/// Sends a report by email: the subject + message composed in the Send Mail modal (plain text, plus the
/// HTML rendering the UI made of it — built server-side from the text when absent), to the To / Cc lists,
/// with the optional exported report file(s) attached. Nothing is persisted.
/// </summary>
public sealed record SendReportEmailCommand(
    string ProjectCode,
    long ReportId,
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    string Subject,
    string Body,
    string? HtmlBody,
    IReadOnlyList<EmailAttachment> Attachments
) : IRequest<Result<SendReportEmailResponse>>
{
    private static readonly char[] Separators = [',', ';', ' ', '\t', '\r', '\n'];

    /// <summary>Splits "a@x.com, b@x.com; c@x.com" into distinct addresses (order kept, case-insensitive de-dup).</summary>
    public static IReadOnlyList<string> SplitAddresses(string? addresses) =>
        (addresses ?? string.Empty)
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
