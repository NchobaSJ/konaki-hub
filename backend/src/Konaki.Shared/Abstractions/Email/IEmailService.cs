
namespace Konaki.Shared.Abstractions.Email;

public interface IEmailService
{
    Task SendAsync(
        string recipientEmail,
        string subject,
        string htmlBody,
        CancellationToken cancellationToken = default,
        string? textBody = null
    );
}
