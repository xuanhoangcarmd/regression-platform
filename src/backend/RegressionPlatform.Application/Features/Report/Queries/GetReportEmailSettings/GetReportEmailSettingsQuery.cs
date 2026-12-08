using MediatR;
using RegressionPlatform.Application.Features.Report.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Report.Queries.GetReportEmailSettings;

/// <summary>Whether the server can send report emails (SMTP configured), the sender address and the attachment cap.</summary>
public sealed record GetReportEmailSettingsQuery : IRequest<Result<ReportEmailSettingsResponse>>;
