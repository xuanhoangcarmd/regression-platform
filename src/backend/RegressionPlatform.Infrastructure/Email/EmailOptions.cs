namespace RegressionPlatform.Infrastructure.Email;

/// <summary>
/// SMTP settings for outgoing mail (report "Send Mail"), bound from the <c>Email</c> config section.
/// Delivery is disabled (the UI shows a notice) until <see cref="Host"/> and <see cref="FromAddress"/> are set.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>SMTP server host name, e.g. smtp.office365.com. Empty = email delivery disabled.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>SMTP port: 587 (STARTTLS, default), 465 (implicit TLS) or 25.</summary>
    public int Port { get; set; } = 587;

    /// <summary>Connection security: Auto (default), StartTls, SslOnConnect or None.</summary>
    public string Security { get; set; } = "Auto";

    /// <summary>SMTP login; empty = no authentication (e.g. an internal relay).</summary>
    public string? UserName { get; set; }

    public string? Password { get; set; }

    /// <summary>Sender address every report email is sent from.</summary>
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "Regression Platform";

    /// <summary>Upper bound for the attachments of one email, in MB. Default 25 (the usual mail-server limit).</summary>
    public int MaxAttachmentMb { get; set; } = 25;

    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>Addresses pre-filled in the To list of every report email (the sender can still add / remove).</summary>
    public IReadOnlyList<string> DefaultTo { get; set; } = [];

    /// <summary>Addresses pre-filled in the Cc list of every report email.</summary>
    public IReadOnlyList<string> DefaultCc { get; set; } = [];

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}
