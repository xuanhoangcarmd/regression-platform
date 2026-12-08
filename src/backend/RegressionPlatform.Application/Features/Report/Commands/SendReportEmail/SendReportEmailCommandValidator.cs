using FluentValidation;

namespace RegressionPlatform.Application.Features.Report.Commands.SendReportEmail;

public sealed class SendReportEmailCommandValidator : AbstractValidator<SendReportEmailCommand>
{
    public const int MaxSubjectLength = 300;
    public const int MaxBodyLength = 50_000;
    public const int MaxHtmlBodyLength = 400_000;
    public const int MaxRecipients = 50;
    public const int MaxAttachments = 5;

    public SendReportEmailCommandValidator()
    {
        RuleFor(x => x.ProjectCode).NotEmpty();
        RuleFor(x => x.ReportId).GreaterThan(0);

        RuleFor(x => x.To).NotEmpty().WithMessage("At least one recipient is required.");
        RuleFor(x => x.To.Count + x.Cc.Count)
            .LessThanOrEqualTo(MaxRecipients)
            .WithMessage($"At most {MaxRecipients} recipients (To + Cc) per email.");
        RuleForEach(x => x.To).EmailAddress().WithMessage("'{PropertyValue}' is not a valid email address.");
        RuleForEach(x => x.Cc).EmailAddress().WithMessage("'{PropertyValue}' is not a valid email address.");

        RuleFor(x => x.Subject).NotEmpty().MaximumLength(MaxSubjectLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(MaxBodyLength);
        RuleFor(x => x.HtmlBody).MaximumLength(MaxHtmlBodyLength);

        RuleFor(x => x.Attachments.Count).LessThanOrEqualTo(MaxAttachments);
        RuleForEach(x => x.Attachments).ChildRules(attachment =>
        {
            attachment.RuleFor(a => a.FileName).NotEmpty().MaximumLength(255);
            attachment.RuleFor(a => a.Content).NotEmpty().WithMessage("An attachment is empty.");
        });
    }
}
