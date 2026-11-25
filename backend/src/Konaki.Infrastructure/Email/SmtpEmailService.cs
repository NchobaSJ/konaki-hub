using Konaki.Shared.Abstractions.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Konaki.Infrastructure.Email;

public sealed class SmtpEmailService(
    IOptions<EmailSettings> options, ILogger<SmtpEmailService> logger) : IEmailService
{
    public async Task SendAsync(
        string recipientEmail,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default,
        string? textBody = null)
    {
        var settings = options.Value;
        using var client = new SmtpClient { Timeout = 15000 };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        var phase = "compose";

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
            message.To.Add(MailboxAddress.Parse(recipientEmail));
            message.Subject = subject;
            message.Body = new BodyBuilder { HtmlBody = htmlBody, TextBody = textBody }.ToMessageBody();

            phase = "connect";
            await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort,
                settings.UseTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, deadline.Token);

            if (!string.IsNullOrWhiteSpace(settings.SmtpUsername))
            {
                phase = "authenticate";
                await client.AuthenticateAsync(settings.SmtpUsername, settings.SmtpPassword, deadline.Token);
            }

            phase = "send";
            var result = await client.SendAsync(message, cancellationToken: deadline.Token);
            if (result.AcceptedRecipients.Count == 0)
                throw new EmailDeliveryException();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            logger.LogWarning("SMTP failed during {Phase} with {ErrorType}.", phase, error.GetType().Name);
            throw new EmailDeliveryException();
        }

        try
        {
            await client.DisconnectAsync(true, deadline.Token);
        }
        catch (Exception error)
        {
            logger.LogDebug("SMTP disconnect after acceptance ended with {ErrorType}.", error.GetType().Name);
        }
    }
}
