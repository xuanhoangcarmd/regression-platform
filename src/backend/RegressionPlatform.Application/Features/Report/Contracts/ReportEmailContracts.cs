namespace RegressionPlatform.Application.Features.Report.Contracts;

/// <summary>
/// Whether report emails can be sent from this server, from which address, the attachment cap, and the
/// default To / Cc lists (config <c>Email:DefaultTo</c> / <c>Email:DefaultCc</c>) the UI pre-fills.
/// </summary>
public sealed record ReportEmailSettingsResponse(
    bool Configured,
    string? FromAddress,
    int MaxAttachmentMb,
    IReadOnlyList<string> DefaultTo,
    IReadOnlyList<string> DefaultCc
);

/// <summary>Outcome of sending a report email.</summary>
public sealed record SendReportEmailResponse(int RecipientCount, int CcCount, string FromAddress);
