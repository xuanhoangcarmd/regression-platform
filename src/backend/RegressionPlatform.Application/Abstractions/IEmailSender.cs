using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Abstractions;

/// <summary>A file attached to an outgoing email (already in memory — attachments are small, capped by config).</summary>
public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>An outgoing email: recipients, subject and both body variants (plain text + HTML), plus attachments.</summary>
public sealed record EmailMessage(
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    string Subject,
    string TextBody,
    string HtmlBody,
    IReadOnlyList<EmailAttachment> Attachments
);

/// <summary>
/// What the UI needs to know before composing: is delivery configured, from whom, the attachment cap, and
/// the default To / Cc lists (from config) to pre-fill.
/// </summary>
public sealed record EmailSenderInfo(
    bool Configured,
    string? FromAddress,
    int MaxAttachmentBytes,
    IReadOnlyList<string> DefaultTo,
    IReadOnlyList<string> DefaultCc
);

/// <summary>Sends emails (SMTP in Infrastructure). Handlers never talk to a mail server directly.</summary>
public interface IEmailSender
{
    EmailSenderInfo Info { get; }

    /// <summary>Sends the message; a failure carries a user-readable reason (not configured, server rejected…).</summary>
    Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
