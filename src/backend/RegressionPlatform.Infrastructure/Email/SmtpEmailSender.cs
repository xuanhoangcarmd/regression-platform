using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;
using RegressionPlatform.Application.Abstractions;
using RegressionPlatform.Shared.Results;

namespace RegressionPlatform.Infrastructure.Email;

/// <summary>Sends mail through the SMTP server configured in <see cref="EmailOptions"/> (MailKit).</summary>
public sealed class SmtpEmailSender(EmailOptions options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private const string FallbackContentType = "application/octet-stream";

    public EmailSenderInfo Info =>
        new(
            options.IsConfigured,
            options.IsConfigured ? options.FromAddress : null,
            options.MaxAttachmentMb * 1024 * 1024,
            options.DefaultTo,
            options.DefaultCc
        );

    public async Task<Result> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (!options.IsConfigured)
        {
            return Result.Failure(
                new Error("Email.NotConfigured", "Email delivery is not configured on the server (Email:Host / Email:FromAddress).")
            );
        }

        MimeMessage mime;
        try
        {
            mime = Build(message);
        }
        catch (ParseException exception)
        {
            return Result.Failure(new Error("Email.InvalidAddress", $"Invalid email address: {exception.Message}"));
        }

        try
        {
            using var client = new SmtpClient { Timeout = options.TimeoutSeconds * 1000 };
            await client.ConnectAsync(options.Host, options.Port, ParseSecurity(options.Security), cancellationToken);
            if (!string.IsNullOrWhiteSpace(options.UserName))
            {
                await client.AuthenticateAsync(options.UserName, options.Password ?? string.Empty, cancellationToken);
            }
            await client.SendAsync(new SendRequest(mime), cancellationToken);
            await client.DisconnectAsync(quit: true, cancellationToken);

            logger.LogInformation(
                "Email '{Subject}' sent to {ToCount} recipient(s) ({CcCount} cc, {AttachmentCount} attachment(s))",
                message.Subject,
                message.To.Count,
                message.Cc.Count,
                message.Attachments.Count
            );
            return Result.Success();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Sending email '{Subject}' via {Host}:{Port} failed", message.Subject, options.Host, options.Port);
            return Result.Failure(new Error("Email.SendFailed", $"The mail server rejected the message: {exception.Message}"));
        }
    }

    private MimeMessage Build(EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(options.FromName, options.FromAddress));
        foreach (var address in message.To)
        {
            mime.To.Add(MailboxAddress.Parse(address));
        }
        foreach (var address in message.Cc)
        {
            mime.Cc.Add(MailboxAddress.Parse(address));
        }
        mime.Subject = message.Subject;

        var body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody };
        foreach (var attachment in message.Attachments)
        {
            var contentType = ContentType.TryParse(attachment.ContentType, out var parsed)
                ? parsed
                : ContentType.Parse(FallbackContentType);
            body.Attachments.Add(attachment.FileName, attachment.Content, contentType);
        }
        mime.Body = body.ToMessageBody();
        return mime;
    }

    private static SecureSocketOptions ParseSecurity(string security) =>
        security.Trim().ToLowerInvariant() switch
        {
            "starttls" => SecureSocketOptions.StartTls,
            "sslonconnect" or "ssl" or "tls" => SecureSocketOptions.SslOnConnect,
            "none" => SecureSocketOptions.None,
            _ => SecureSocketOptions.Auto,
        };
}
