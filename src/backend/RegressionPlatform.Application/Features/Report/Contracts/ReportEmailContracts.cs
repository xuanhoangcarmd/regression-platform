namespace RegressionPlatform.Application.Features.Report.Contracts;

/// <summary>Whether report emails can be sent from this server, from which address, and the attachment cap.</summary>
public sealed record ReportEmailSettingsResponse(bool Configured, string? FromAddress, int MaxAttachmentMb);

/// <summary>Outcome of sending a report email.</summary>
public sealed record SendReportEmailResponse(int RecipientCount, int CcCount, string FromAddress);
