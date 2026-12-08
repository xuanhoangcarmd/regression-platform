using MediatR;
using RegressionPlatform.Application.Abstractions;
using RegressionPlatform.Application.Features.Projects;
using RegressionPlatform.Application.Features.Report.Contracts;
using RegressionPlatform.Application.Features.Report.Email;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Application.Features.Report.Commands.SendReportEmail;

public sealed class SendReportEmailCommandHandler(
    IReportRepository reportRepository,
    IProjectRepository projectRepository,
    IEmailSender emailSender
) : IRequestHandler<SendReportEmailCommand, Result<SendReportEmailResponse>>
{
    public async Task<Result<SendReportEmailResponse>> Handle(SendReportEmailCommand request, CancellationToken cancellationToken)
    {
        var projectId = await projectRepository.GetIdByCodeAsync(request.ProjectCode, cancellationToken);
        if (projectId is null)
        {
            return Result<SendReportEmailResponse>.NotFound(
                new Error("Project.NotFound", $"Project '{request.ProjectCode}' does not exist.")
            );
        }

        var report = await reportRepository.GetByIdAsync(request.ReportId, cancellationToken);
        if (report is null || report.ProjectId != projectId.Value)
        {
            return Result<SendReportEmailResponse>.NotFound(
                new Error("Report.NotFound", $"Report {request.ReportId} does not exist in the project.")
            );
        }

        var sender = emailSender.Info;
        if (!sender.Configured || sender.FromAddress is null)
        {
            return Result<SendReportEmailResponse>.Failure(
                new Error("Email.NotConfigured", "Email delivery is not configured on the server. Ask an administrator to set the Email settings.")
            );
        }

        var attachmentBytes = request.Attachments.Sum(attachment => (long)attachment.Content.Length);
        if (attachmentBytes > sender.MaxAttachmentBytes)
        {
            return Result<SendReportEmailResponse>.Failure(
                new Error(
                    "Email.AttachmentTooLarge",
                    $"Attachments total {attachmentBytes / 1024d / 1024d:0.#} MB; the limit is {sender.MaxAttachmentBytes / 1024 / 1024} MB."
                )
            );
        }

        // Cc addresses that are already in To would get the mail twice — drop them.
        var cc = request.Cc.Where(address => !request.To.Contains(address, StringComparer.OrdinalIgnoreCase)).ToList();
        var message = new EmailMessage(
            request.To,
            cc,
            request.Subject.Trim(),
            request.Body,
            string.IsNullOrWhiteSpace(request.HtmlBody) ? ReportEmailBodyFormatter.ToHtml(request.Body) : request.HtmlBody,
            request.Attachments
        );

        var sent = await emailSender.SendAsync(message, cancellationToken);
        if (sent.IsFailure)
        {
            return Result<SendReportEmailResponse>.Failure([.. sent.Errors]);
        }

        return new SendReportEmailResponse(request.To.Count, cc.Count, sender.FromAddress);
    }
}
