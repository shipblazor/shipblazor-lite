using System.Collections.Concurrent;
using System.Net;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MimeKit;
using SaaSStarter.Web.Data;

namespace SaaSStarter.Web.Features.Email;

public sealed record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);

/// <summary>Send a transactional email. Emails are queued and delivered in the background (see Jobs/BackgroundJobs.cs).</summary>
public interface IEmailService
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

/// <summary>How queued emails actually leave: SMTP, or the development outbox.</summary>
public interface IEmailTransport
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed class EmailOptions
{
    public const string Section = "Email";

    public string FromAddress { get; set; } = "no-reply@example.com";
    public string FromName { get; set; } = "SaaSStarter";
    public SmtpOptions Smtp { get; set; } = new();

    public sealed class SmtpOptions
    {
        /// <summary>Leave empty to use the development outbox instead of a real server.</summary>
        public string? Host { get; set; }
        public int Port { get; set; } = 587;
        public string? Username { get; set; }
        public string? Password { get; set; }
        public bool UseStartTls { get; set; } = true;
    }
}

/// <summary>
/// Works with any provider that offers SMTP: Resend, Postmark, SendGrid, Amazon SES, Mailgun, Brevo, Microsoft 365...
/// </summary>
public sealed class SmtpEmailService(IOptions<EmailOptions> options, ILogger<SmtpEmailService> logger) : IEmailTransport
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(o.FromName, o.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(o.Smtp.Host!, o.Smtp.Port,
            o.Smtp.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto, cancellationToken);
        if (!string.IsNullOrEmpty(o.Smtp.Username))
        {
            await client.AuthenticateAsync(o.Smtp.Username, o.Smtp.Password ?? "", cancellationToken);
        }
        await client.SendAsync(new SendRequest(mime), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);

        logger.LogInformation("Sent email '{Subject}' to {To}", message.Subject, message.To);
    }
}

/// <summary>Development stand-in: keeps sent emails in memory so you can read them at /dev/emails.</summary>
public sealed class DevOutbox : IEmailTransport
{
    private readonly ConcurrentQueue<(DateTime SentUtc, EmailMessage Message)> messages = new();

    public IReadOnlyList<(DateTime SentUtc, EmailMessage Message)> Messages => messages.Reverse().ToList();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        messages.Enqueue((DateTime.UtcNow, message));
        while (messages.Count > 200 && messages.TryDequeue(out _)) { }
        return Task.CompletedTask;
    }
}

/// <summary>Plain, email-client-safe HTML layout shared by every email.</summary>
public sealed class EmailTemplates(IOptions<EmailOptions> options)
{
    private string Brand => options.Value.FromName;

    public EmailMessage Action(string to, string subject, string heading, string intro, string buttonText, string url, string? footnote = null)
    {
        // url may arrive already HTML-encoded (ASP.NET Identity does this); decode once, then encode once.
        var rawUrl = WebUtility.HtmlDecode(url);
        var safeUrl = WebUtility.HtmlEncode(rawUrl);

        var html = $"""
            <!DOCTYPE html>
            <html><body style="margin:0;background:#f4f5f7;font-family:Segoe UI,Helvetica,Arial,sans-serif;color:#1f2328">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="padding:32px 12px">
                <tr><td align="center">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:520px;background:#fff;border-radius:8px;padding:32px">
                    <tr><td style="font-size:14px;color:#57606a;padding-bottom:16px">{WebUtility.HtmlEncode(Brand)}</td></tr>
                    <tr><td style="font-size:22px;font-weight:600;padding-bottom:12px">{WebUtility.HtmlEncode(heading)}</td></tr>
                    <tr><td style="font-size:15px;line-height:1.5;padding-bottom:24px">{WebUtility.HtmlEncode(intro)}</td></tr>
                    <tr><td style="padding-bottom:24px">
                      <a href="{safeUrl}" style="background:#1b6ec2;color:#fff;text-decoration:none;padding:12px 20px;border-radius:6px;font-weight:600;display:inline-block">{WebUtility.HtmlEncode(buttonText)}</a>
                    </td></tr>
                    <tr><td style="font-size:12px;color:#57606a;line-height:1.5">
                      If the button doesn't work, paste this link into your browser:<br><a href="{safeUrl}" style="color:#1b6ec2;word-break:break-all">{safeUrl}</a>
                      {(footnote is null ? "" : "<br><br>" + WebUtility.HtmlEncode(footnote))}
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body></html>
            """;

        var text = $"{heading}\n\n{intro}\n\n{buttonText}: {rawUrl}\n" + (footnote is null ? "" : $"\n{footnote}\n");
        return new EmailMessage(to, subject, html, text);
    }

    public EmailMessage Text(string to, string subject, string heading, string body)
    {
        var html = $"""
            <!DOCTYPE html>
            <html><body style="font-family:Segoe UI,Helvetica,Arial,sans-serif;color:#1f2328">
              <p style="font-size:14px;color:#57606a">{WebUtility.HtmlEncode(Brand)}</p>
              <h1 style="font-size:22px">{WebUtility.HtmlEncode(heading)}</h1>
              <p style="font-size:15px;line-height:1.5">{WebUtility.HtmlEncode(body)}</p>
            </body></html>
            """;
        return new EmailMessage(to, subject, html, $"{heading}\n\n{body}\n");
    }
}

/// <summary>Routes ASP.NET Identity's account emails through <see cref="IEmailService"/>.</summary>
internal sealed class IdentityEmailSender(IEmailService email, EmailTemplates templates) : IEmailSender<ApplicationUser>
{
    public Task SendConfirmationLinkAsync(ApplicationUser user, string emailAddress, string confirmationLink) =>
        email.SendAsync(templates.Action(emailAddress, "Confirm your email", "Confirm your email",
            "Thanks for signing up. Please confirm your email address to finish creating your account.",
            "Confirm email", confirmationLink));

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string emailAddress, string resetLink) =>
        email.SendAsync(templates.Action(emailAddress, "Reset your password", "Reset your password",
            "We received a request to reset your password.", "Choose a new password", resetLink,
            "If you didn't ask for this, you can ignore this email."));

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string emailAddress, string resetCode) =>
        email.SendAsync(templates.Text(emailAddress, "Reset your password", "Reset your password",
            $"Use this code to reset your password: {resetCode}"));
}

public static class EmailServiceCollectionExtensions
{
    /// <summary>Uses SMTP when Email:Smtp:Host is set; otherwise the in-memory development outbox.</summary>
    public static IServiceCollection AddAppEmail(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.Section));
        services.AddSingleton<EmailTemplates>();
        services.AddSingleton<IEmailSender<ApplicationUser>, IdentityEmailSender>();

        var host = configuration[$"{EmailOptions.Section}:Smtp:Host"];
        if (!string.IsNullOrWhiteSpace(host))
        {
            services.AddSingleton<IEmailTransport, SmtpEmailService>();
        }
        else if (environment.IsDevelopment())
        {
            services.AddSingleton<DevOutbox>();
            services.AddSingleton<IEmailTransport>(sp => sp.GetRequiredService<DevOutbox>());
        }
        else
        {
            throw new InvalidOperationException(
                "Email is not configured. Set Email:Smtp:Host (and credentials) for non-development environments.");
        }

        // Emails go through a durable queue and a background sender with retries.
        services.AddSingleton<Jobs.EmailQueueSignal>();
        services.AddSingleton<IEmailService, Jobs.QueuedEmailService>();
        services.AddHostedService<Jobs.EmailDeliveryWorker>();
        return services;
    }
}
