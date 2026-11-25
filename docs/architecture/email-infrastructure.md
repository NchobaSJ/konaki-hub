# Email infrastructure

`Konaki.Api` composes the Identity and Infrastructure projects. Identity depends on `Konaki.Shared` for `IEmailService`. Infrastructure implements that contract with MailKit and MimeKit.Core. Other business modules can use the same contract without depending on SMTP.

MailKit is pinned at 5.0.0 and resolves MimeKit.Core 5.0.0. MailKit 5 moved the `SendAsync(MimeMessage, ...)` convenience overload into an extension in the `MailKit` namespace. Importing that namespace exposes the overload, which builds an `ISendRequest` and returns a `SendResult`. The adapter checks that the SMTP server accepted a recipient. [MailKit 5 release notes](https://github.com/jstedfast/MailKit/blob/master/ReleaseNotes.md)

The adapter uses a single SMTP connection per send, optional username and password authentication, and a 15-second operation deadline. Development can connect without TLS on the Compose network. Other environments require SMTP STARTTLS. An SMTP failure is logged by operation and exception type. The verification service logs the affected account ID when delivery cannot be confirmed. SMTP acceptance can precede a disconnect failure, so a failed QUIT does not change the delivery result.

Identity creates and saves the account before attempting email. SMTP exceptions leave the account eligible for resend. A future transactional outbox can replace synchronous delivery through the existing shared contract and template. A transport interruption can leave acceptance uncertain and retries can generate duplicate mail.

## Token and key lifecycle

Identity uses its built-in Data Protection token implementation with a dedicated provider name and a default lifetime of 24 hours. Password reset and other token options keep their existing configuration. The email URL wraps the Identity token in Base64URL. Validation binds it to the account, security stamp, provider purpose, and time window.

The development API uses application name `Konaki` and explicitly writes its key ring under `/root/.aspnet/DataProtection-Keys`. The `dataprotection_keys` volume persists across API recreation. The directory is used by the container's root user. For production, provide a persistent key store shared by all API replicas and restrict key access to the service identity. Protect keys at rest, and retain them across deploys and rotations for as long as active tokens require them.

Production also needs HTTPS for user-facing URLs, a trusted proxy configuration, SMTP credentials in a secret store, a verified sending domain, and access logs that redact verification query strings. Use shared rate-limit state or enforce appropriate limits at a trusted ingress before scaling beyond a single instance.
