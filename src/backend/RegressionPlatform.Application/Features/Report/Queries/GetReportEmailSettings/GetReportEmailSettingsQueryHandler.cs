using MediatR;
using RegressionPlatform.Application.Abstractions;
using RegressionPlatform.Application.Features.Report.Contracts;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Report.Queries.GetReportEmailSettings;

public sealed class GetReportEmailSettingsQueryHandler(IEmailSender emailSender)
    : IRequestHandler<GetReportEmailSettingsQuery, Result<ReportEmailSettingsResponse>>
{
    public Task<Result<ReportEmailSettingsResponse>> Handle(GetReportEmailSettingsQuery request, CancellationToken cancellationToken)
    {
        var info = emailSender.Info;
        var response = new ReportEmailSettingsResponse(
            info.Configured,
            info.FromAddress,
            info.MaxAttachmentBytes / 1024 / 1024,
            info.DefaultTo,
            info.DefaultCc
        );
        return Task.FromResult(Result<ReportEmailSettingsResponse>.Success(response));
    }
}
