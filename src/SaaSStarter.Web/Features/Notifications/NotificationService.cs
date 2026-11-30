using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Data;
using SaaSStarter.Web.Features.Tenancy;

namespace SaaSStarter.Web.Features.Notifications;

/// <summary>
/// An in-app notification for one person. The text is built when shown, in the reader's language,
/// from <see cref="Kind"/> and the two arguments.
/// </summary>
public class Notification
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    [MaxLength(450)]
    public required string UserId { get; set; }

    public Guid? OrganizationId { get; set; }

    [MaxLength(64)]
    public required string Kind { get; set; }

    [MaxLength(256)]
    public string? Arg1 { get; set; }

    [MaxLength(256)]
    public string? Arg2 { get; set; }

    [MaxLength(256)]
    public string? Link { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public DateTime? ReadUtc { get; set; }
}

public static class NotificationKinds
{
    /// <summary>Arg1 = who joined, Arg2 = organization.</summary>
    public const string MemberJoined = "member.joined";
    /// <summary>Arg1 = who left, Arg2 = organization.</summary>
    public const string MemberLeft = "member.left";
    /// <summary>Arg2 = organization.</summary>
    public const string OwnershipReceived = "org.ownership_received";
}

public sealed class NotificationService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public async Task NotifyUserAsync(string userId, string kind, string? arg1 = null, string? arg2 = null, string? link = null, Guid? organizationId = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        db.Notifications.Add(new Notification { UserId = userId, Kind = kind, Arg1 = arg1, Arg2 = arg2, Link = link, OrganizationId = organizationId });
        await db.SaveChangesAsync();
    }

    /// <summary>Notifies the organization's owners and admins (optionally skipping one person, e.g. whoever did it).</summary>
    public async Task NotifyAdminsAsync(Guid organizationId, string kind, string? arg1 = null, string? link = null, string? exceptUserId = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var orgName = await db.Organizations.Where(o => o.Id == organizationId).Select(o => o.Name).FirstOrDefaultAsync();
        var admins = await db.OrganizationMembers
            .Where(m => m.OrganizationId == organizationId && m.Role >= OrgRole.Admin && m.UserId != exceptUserId)
            .Select(m => m.UserId)
            .ToListAsync();

        foreach (var userId in admins)
        {
            db.Notifications.Add(new Notification { UserId = userId, Kind = kind, Arg1 = arg1, Arg2 = orgName, Link = link, OrganizationId = organizationId });
        }
        await db.SaveChangesAsync();
    }

    public async Task<int> CountUnreadAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Notifications.CountAsync(n => n.UserId == userId && n.ReadUtc == null);
    }

    public async Task<IReadOnlyList<Notification>> ListAsync(string userId, int take = 50)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedUtc)
            .Take(take)
            .ToListAsync();
    }

    public async Task MarkAllReadAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        await db.Notifications.Where(n => n.UserId == userId && n.ReadUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadUtc, now));
    }
}
