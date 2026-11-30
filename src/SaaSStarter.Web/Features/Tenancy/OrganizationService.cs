using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Data;
using SaaSStarter.Web.Features.Audit;
using SaaSStarter.Web.Features.Notifications;

namespace SaaSStarter.Web.Features.Tenancy;

public sealed record Membership(Guid OrganizationId, string Name, string Slug, OrgRole Role);

public sealed record MemberInfo(Guid MemberId, string UserId, string Email, string? DisplayName, OrgRole Role, DateTime JoinedUtc);

/// <summary>
/// Organization and membership operations. Takes the user id explicitly so it works
/// anywhere: Blazor components, minimal API endpoints, background jobs.
/// </summary>
public sealed partial class OrganizationService(
    IDbContextFactory<ApplicationDbContext> dbFactory, AuditLog audit, NotificationService notifications)
{
    public async Task<IReadOnlyList<Membership>> GetMembershipsAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.OrganizationMembers
            .Where(m => m.UserId == userId)
            .OrderBy(m => m.Organization.Name)
            .Select(m => new Membership(m.OrganizationId, m.Organization.Name, m.Organization.Slug, m.Role))
            .ToListAsync();
    }

    /// <summary>The user's active organization: their saved choice if still valid, otherwise their oldest membership.</summary>
    public async Task<Membership?> GetCurrentAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var preferred = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.CurrentOrganizationId)
            .FirstOrDefaultAsync();

        var memberships = db.OrganizationMembers.Where(m => m.UserId == userId);

        if (preferred is Guid preferredId)
        {
            var match = await memberships
                .Where(m => m.OrganizationId == preferredId)
                .Select(m => new Membership(m.OrganizationId, m.Organization.Name, m.Organization.Slug, m.Role))
                .FirstOrDefaultAsync();
            if (match is not null)
            {
                return match;
            }
        }

        return await memberships
            .OrderBy(m => m.JoinedUtc)
            .Select(m => new Membership(m.OrganizationId, m.Organization.Name, m.Organization.Slug, m.Role))
            .FirstOrDefaultAsync();
    }

    public async Task<bool> SwitchAsync(string userId, Guid organizationId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var isMember = await db.OrganizationMembers
            .AnyAsync(m => m.UserId == userId && m.OrganizationId == organizationId);
        if (!isMember)
        {
            return false;
        }

        var user = await db.Users.FirstAsync(u => u.Id == userId);
        user.CurrentOrganizationId = organizationId;
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Creates an organization, makes the user its Owner, and switches them to it.</summary>
    public async Task<Membership> CreateAsync(string userId, string name)
    {
        name = name.Trim();
        await using var db = await dbFactory.CreateDbContextAsync();

        var baseSlug = Slugify(name);
        var slug = baseSlug;
        for (var i = 2; await db.Organizations.AnyAsync(o => o.Slug == slug); i++)
        {
            slug = $"{baseSlug}-{i}";
        }

        var org = new Organization { Name = name, Slug = slug };
        db.Organizations.Add(org);
        db.OrganizationMembers.Add(new OrganizationMember
        {
            OrganizationId = org.Id,
            UserId = userId,
            Role = OrgRole.Owner,
        });

        var user = await db.Users.FirstAsync(u => u.Id == userId);
        user.CurrentOrganizationId = org.Id;

        await db.SaveChangesAsync();
        await audit.RecordAsync(org.Id, AuditActions.OrganizationCreated, org.Name);
        return new Membership(org.Id, org.Name, org.Slug, OrgRole.Owner);
    }

    public async Task<IReadOnlyList<MemberInfo>> GetMembersAsync(Guid organizationId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.OrganizationMembers
            .Where(m => m.OrganizationId == organizationId)
            .OrderByDescending(m => m.Role).ThenBy(m => m.JoinedUtc)
            .Select(m => new MemberInfo(m.Id, m.UserId, m.User.Email ?? "", m.User.DisplayName, m.Role, m.JoinedUtc))
            .ToListAsync();
    }

    /// <summary>Removes a member. Owners cannot be removed (transfer ownership first).</summary>
    public async Task<bool> RemoveMemberAsync(Guid organizationId, Guid memberId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var member = await db.OrganizationMembers
            .FirstOrDefaultAsync(m => m.Id == memberId && m.OrganizationId == organizationId);
        if (member is null || member.Role == OrgRole.Owner)
        {
            return false;
        }

        var email = await db.Users.Where(u => u.Id == member.UserId).Select(u => u.Email).FirstOrDefaultAsync();
        db.OrganizationMembers.Remove(member);
        await db.SaveChangesAsync();
        await audit.RecordAsync(organizationId, AuditActions.MemberRemoved, email);
        return true;
    }

    public async Task RenameAsync(Guid organizationId, string name)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await db.Organizations.Where(o => o.Id == organizationId)
            .ExecuteUpdateAsync(set => set.SetProperty(o => o.Name, name.Trim()));
        await audit.RecordAsync(organizationId, AuditActions.OrganizationRenamed, name.Trim());
    }

    /// <summary>Removes the user from the organization. Owners can't leave (delete or transfer first).</summary>
    public async Task<bool> LeaveAsync(string userId, Guid organizationId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var member = await db.OrganizationMembers
            .FirstOrDefaultAsync(m => m.OrganizationId == organizationId && m.UserId == userId);
        if (member is null || member.Role == OrgRole.Owner)
        {
            return false;
        }

        db.OrganizationMembers.Remove(member);
        var user = await db.Users.FirstAsync(u => u.Id == userId);
        if (user.CurrentOrganizationId == organizationId)
        {
            user.CurrentOrganizationId = null;
        }
        await db.SaveChangesAsync();
        await audit.RecordAsync(organizationId, AuditActions.MemberLeft, user.Email);
        await notifications.NotifyAdminsAsync(organizationId, NotificationKinds.MemberLeft, user.Email, "app/members");
        return true;
    }

    /// <summary>
    /// Deletes the organization with all its data (projects, members, invitations cascade).
    /// </summary>
    public async Task<bool> DeleteAsync(Guid organizationId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Id == organizationId);
        if (org is null)
        {
            return false;
        }

        await db.Users.Where(u => u.CurrentOrganizationId == organizationId)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.CurrentOrganizationId, (Guid?)null));
        db.Organizations.Remove(org);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Makes another member the Owner; the current owner becomes an Admin.</summary>
    public async Task<bool> TransferOwnershipAsync(Guid organizationId, string currentOwnerId, Guid newOwnerMemberId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var members = await db.OrganizationMembers.Where(m => m.OrganizationId == organizationId).ToListAsync();
        var owner = members.FirstOrDefault(m => m.UserId == currentOwnerId && m.Role == OrgRole.Owner);
        var next = members.FirstOrDefault(m => m.Id == newOwnerMemberId);
        if (owner is null || next is null || next.Id == owner.Id)
        {
            return false;
        }

        owner.Role = OrgRole.Admin;
        next.Role = OrgRole.Owner;
        await db.SaveChangesAsync();

        var email = await db.Users.Where(u => u.Id == next.UserId).Select(u => u.Email).FirstOrDefaultAsync();
        var orgName = await db.Organizations.Where(o => o.Id == organizationId).Select(o => o.Name).FirstAsync();
        await audit.RecordAsync(organizationId, AuditActions.OwnershipTransferred, email);
        await notifications.NotifyUserAsync(next.UserId, NotificationKinds.OwnershipReceived, null, orgName, "app/settings", organizationId);
        return true;
    }

    /// <summary>Organizations the user owns, with how many other members each has (used before deleting an account).</summary>
    public async Task<IReadOnlyList<(Guid Id, string Name, int OtherMembers)>> GetOwnedAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var owned = await db.OrganizationMembers
            .Where(m => m.UserId == userId && m.Role == OrgRole.Owner)
            .Select(m => new
            {
                m.OrganizationId,
                m.Organization.Name,
                Others = m.Organization.Members.Count(x => x.UserId != userId),
            })
            .ToListAsync();
        return owned.Select(o => (o.OrganizationId, o.Name, o.Others)).ToList();
    }

    public static string Slugify(string name)
    {
        var slug = NonSlugChars().Replace(name.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > 60)
        {
            slug = slug[..60].Trim('-');
        }
        return slug.Length == 0 ? "org" : slug;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugChars();
}
