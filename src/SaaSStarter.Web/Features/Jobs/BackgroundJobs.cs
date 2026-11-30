using System.ComponentModel.DataAnnotations;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Data;
using SaaSStarter.Web.Features.Email;
using SaaSStarter.Web.Features.Notifications;
using SaaSStarter.Web.Features.Tenancy;

namespace SaaSStarter.Web.Features.Jobs;

/// <summary>An email waiting to be sent. Stored in the database, so nothing is lost if the app restarts.</summary>
public class EmailQueueItem
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    [MaxLength(256)]
    public required string To { get; set; }

    [MaxLength(300)]
    public required string Subject { get; set; }

    public required string HtmlBody { get; set; }
    public required string TextBody { get; set; }

    public int Attempts { get; set; }
    public DateTime NextAttemptUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SentUtc { get; set; }

    [MaxLength(500)]
    public string? LastError { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// The app's <see cref="IEmailService"/>: puts emails in the database queue and wakes the sender.
/// Pages never wait on (or fail because of) the email provider.
/// </summary>
public sealed class QueuedEmailService(IDbContextFactory<ApplicationDbContext> dbFactory, EmailQueueSignal signal) : IEmailService
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.EmailQueue.Add(new EmailQueueItem { To = message.To, Subject = message.Subject, HtmlBody = message.HtmlBody, TextBody = message.TextBody });
        await db.SaveChangesAsync(cancellationToken);
        signal.Notify();
    }
}

public sealed class EmailQueueSignal
{
    private readonly Channel<bool> channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Notify() => channel.Writer.TryWrite(true);

    public async Task WaitAsync(TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            await channel.Reader.ReadAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }
    }
}

/// <summary>
/// Sends queued emails through the configured transport (SMTP or the dev outbox). Failed sends are retried
/// with growing delays (1, 2, 4, 8, 16 minutes) and then given up, with the error kept for the admin page.
/// Safe with several app instances: each email is claimed before it's sent.
/// </summary>
public sealed class EmailDeliveryWorker(
    IDbContextFactory<ApplicationDbContext> dbFactory, IEmailTransport transport, EmailQueueSignal signal, ILogger<EmailDeliveryWorker> logger)
    : BackgroundService
{
    public const int MaxAttempts = 6;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendDueAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Email queue pass failed");
            }
            await signal.WaitAsync(TimeSpan.FromSeconds(15), stoppingToken);
        }
    }

    private async Task SendDueAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;
        var due = await db.EmailQueue
            .Where(e => e.SentUtc == null && e.Attempts < MaxAttempts && e.NextAttemptUtc <= now)
            .OrderBy(e => e.CreatedUtc).Take(20).ToListAsync(ct);

        foreach (var item in due)
        {
            // Claim it so another instance doesn't send it too.
            var claimedUntil = DateTime.UtcNow.AddMinutes(5);
            var claimed = await db.EmailQueue
                .Where(e => e.Id == item.Id && e.NextAttemptUtc == item.NextAttemptUtc && e.SentUtc == null)
                .ExecuteUpdateAsync(set => set.SetProperty(e => e.NextAttemptUtc, claimedUntil), ct);
            if (claimed == 0)
            {
                continue;
            }

            try
            {
                await transport.SendAsync(new EmailMessage(item.To, item.Subject, item.HtmlBody, item.TextBody), ct);
                var sent = DateTime.UtcNow;
                await db.EmailQueue.Where(e => e.Id == item.Id)
                    .ExecuteUpdateAsync(set => set.SetProperty(e => e.SentUtc, sent).SetProperty(e => e.Attempts, item.Attempts + 1), ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                var attempts = item.Attempts + 1;
                var next = DateTime.UtcNow.AddMinutes(Math.Pow(2, attempts - 1));
                var error = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                await db.EmailQueue.Where(e => e.Id == item.Id).ExecuteUpdateAsync(set => set
                    .SetProperty(e => e.Attempts, attempts)
                    .SetProperty(e => e.NextAttemptUtc, next)
                    .SetProperty(e => e.LastError, error), ct);
                logger.LogWarning(ex, "Sending email {Id} to {To} failed (attempt {Attempt})", item.Id, item.To, attempts);
            }
        }
    }
}

/// <summary>
/// Daily housekeeping: removing old invitations, sent emails and read notifications. Add your own recurring work to <see cref="RunOnceAsync"/>.
/// </summary>
public sealed class MaintenanceWorker(IServiceScopeFactory scopes, ILogger<MaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Maintenance run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync(CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = DateTime.UtcNow;

        var invitations = await db.Invitations.Where(i => i.AcceptedUtc == null && i.ExpiresUtc < now.AddDays(-30)).ExecuteDeleteAsync(ct);
        var emails = await db.EmailQueue.Where(e => e.SentUtc != null && e.SentUtc < now.AddDays(-30)).ExecuteDeleteAsync(ct);
        var read = await db.Notifications.Where(n => n.ReadUtc != null && n.ReadUtc < now.AddDays(-90)).ExecuteDeleteAsync(ct);

        logger.LogInformation("Maintenance: removed {Invitations} invitations, {Emails} sent emails, {Read} read notifications",
            invitations, emails, read);
    }
}
