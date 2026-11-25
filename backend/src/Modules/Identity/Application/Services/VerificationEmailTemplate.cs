using System.Text.Encodings.Web;

namespace Konaki.Identity.Application.Services;

internal static class VerificationEmailTemplate
{
    public const string Subject = "Verify your Konaki email address";

    public static (string Html, string Text) Render(string firstName, string link, double hours)
    {
        var name = HtmlEncoder.Default.Encode(firstName);
        var safeLink = HtmlEncoder.Default.Encode(link);
        var expiry = hours == 1 ? "1 hour" : $"{hours:G} hours";

        var html = $$"""
            <!doctype html>
            <html lang="en">
            <head><meta name="viewport" content="width=device-width, initial-scale=1"></head>
            <body style="margin:0;background:#f1f5f9;padding:20px;color:#172033;font:16px/1.55 Arial,sans-serif;">
              <div style="box-sizing:border-box;max-width:560px;margin:auto;background:#fff;padding:24px;border-radius:12px;">
                <p style="font-size:20px;font-weight:bold;color:#164a43;">Konaki</p>
                <h1 style="font-size:26px;line-height:1.2;">Verify your email address</h1>
                <p>Hello {{name}}, welcome to Konaki. Verify this address to activate your account.</p>
                <p><a style="display:inline-block;padding:12px 18px;border-radius:6px;background:#164a43;color:#fff;text-decoration:none;font-weight:bold;" href="{{safeLink}}">Verify Email Address</a></p>
                <p>If the button does not work, copy this link into your browser:</p>
                <p style="overflow-wrap:anywhere;word-break:break-all;"><a href="{{safeLink}}" style="color:#164a43;">{{safeLink}}</a></p>
                <p>This link expires in {{expiry}}. If you did not register, you can ignore this email.</p>
                <hr style="border:0;border-top:1px solid #e2e8f0;">
                <p style="font-size:13px;color:#475569;">Konaki &middot; Account services</p>
              </div>
            </body>
            </html>
            """;

        var text = $"""
            Hello {firstName},

            Welcome to Konaki. Verify your email address to activate your account:
            {link}

            This link expires in {expiry}. If you did not register, you can ignore this email.

            Konaki Account Services
            """;
        return (html, text);
    }
}
