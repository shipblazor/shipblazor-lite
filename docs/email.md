# Email

All email goes through `IEmailService`:

- **Development without SMTP settings:** emails are kept in memory and shown at `/dev/emails`.
- **Otherwise:** sent by SMTP (MailKit). Any provider with SMTP works: Resend, Postmark, SendGrid, Amazon SES,
  Mailgun, Brevo, Microsoft 365. Outside Development the app won't start without SMTP settings.

```bash
dotnet user-secrets --project src/SaaSStarter.Web set "Email:Smtp:Host" "smtp.resend.com"
dotnet user-secrets --project src/SaaSStarter.Web set "Email:Smtp:Port" "587"
dotnet user-secrets --project src/SaaSStarter.Web set "Email:Smtp:Username" "resend"
dotnet user-secrets --project src/SaaSStarter.Web set "Email:Smtp:Password" "<api key>"
```

Set `Email:FromAddress` to an address on a domain you've verified with your provider (SPF/DKIM), or emails will land in spam.

## Emails the app sends

| Email | Where |
|---|---|
| Confirm your email, reset password | `IdentityEmailSender` in `Features/Email/EmailService.cs` |
| Invitation | `InvitationService.InviteAsync` |

## Sending your own

```csharp
@inject IEmailService Email
@inject EmailTemplates Templates

await Email.SendAsync(Templates.Action(
    to: "jane@example.com",
    subject: "Your report is ready",
    heading: "Your report is ready",
    intro: "The monthly report for Acme is ready to view.",
    buttonText: "Open report",
    url: "https://app.example.com/app/reports/42"));
```

`Templates.Text(...)` makes a plain message without a button. The layout is in `EmailTemplates`; edit the inline
styles there to match your brand (email clients need inline styles).
