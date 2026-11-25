namespace Konaki.Shared.Abstractions.Email;

public sealed class EmailDeliveryException()
    : Exception("The SMTP server did not confirm message acceptance.");
