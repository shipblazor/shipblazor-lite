using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Data;
using SaaSStarter.Web.Features.Audit;
using SaaSStarter.Web.Features.Notifications;
using SaaSStarter.Web.Features.Email;

namespace SaaSStarter.Web.Features.Tenancy;

public sealed record PendingInvitation(Guid Id, string Email, OrgRole Role, DateTime ExpiresUtc);

public sealed record InvitationView(Guid OrganizationId, string OrganizationName, string Email, OrgRole Role, bool IsExpired, bool IsAccepted);

public enum InviteResult { Sent, AlreadyMember }

public enum AcceptResult { Accepted, NotFound, Expired, AlreadyAccepted, EmailMismatch }

public sealed class InvitationService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IEmailService email,
    EmailTemplates templates,
    AuditLog audit,
    NotificationService notifications)
{
    /// <summary>
    /// Emails an invitation link. Re-inviting the same address replaces the previous invitation.
    /// <paramref name="acceptUrl"/> turns the token into the absolute /invite/{token} URL.
    /// </summary>
    public async Task<InviteResult> InviteAsync(Guid organizationId, string invitedByUserId, string emailAddress, OrgRole role, Func<string, string> acceptUrl)
    {
        emailAddress = emailAddress.Trim();
        var normalized = emailAddress.ToUpperInvariant();
        role = role == OrgRole.Owner ? OrgRole.Admin : role; // ownership is never granted by invitation

        await using var db = await dbFactory.CreateDbContextAsync();

        var alreadyMember = await db.OrganizationMembers
            .AnyAsync(m => m.OrganizationId == organizationId && m.User.NormalizedEmail == normalized);
        if (alreadyMember)
        {
            return InviteResult.AlreadyMember;
        }

        // Replace any open invitation for the same address (doesn't consume an extra seat).
        var previous = await db.Invitations
            .Where(i => i.OrganizationId == organizationId && i.AcceptedUtc == null && i.Email.ToUpper() == normalized)
            .ToListAsync();
        db.Invitations.RemoveRange(previous);
        await db.SaveChangesAsync();

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        db.Invitations.Add(new Invitation
        {
            OrganizationId = organizationId,
            Email = emailAddress,
            Role = role,
            TokenHash = Hash(token),
            InvitedByUserId = invitedByUserId,
        });
        await db.SaveChangesAsync();

        var orgName = await db.Organizations.Where(o => o.Id == organizationId).Select(o => o.Name).FirstAsync();
        var inviter = await db.Users.Where(u => u.Id == invitedByUserId)
            .Select(u => u.DisplayName ?? u.Email).FirstOrDefaultAsync() ?? "A teammate";

        await email.SendAsync(templates.Action(
            emailAddress,
            $"You're invited to join {orgName}",
            $"Join {orgName}",
            $"{inviter} invited you to join {orgName} as {role}.",
            "Accept invitation",
            acceptUrl(token),
            "This invitation expires in 7 days. If you weren't expecting it, you can ignore this email."));

        await audit.RecordAsync(organizationId, AuditActions.MemberInvited, emailAddress);
        return InviteResult.Sent;
    }

    public async Task<IReadOnlyList<PendingInvitation>> GetPendingAsync(Guid organizationId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        return await db.Invitations
            .Where(i => i.OrganizationId == organizationId && i.AcceptedUtc == null && i.ExpiresUtc > now)
            .OrderBy(i => i.CreatedUtc)
            .Select(i => new PendingInvitation(i.Id, i.Email, i.Role, i.ExpiresUtc))
            .ToListAsync();
    }

    public async Task RevokeAsync(Guid organizationId, Guid invitationId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var email = await db.Invitations.Where(i => i.Id == invitationId && i.OrganizationId == organizationId).Select(i => i.Email).FirstOrDefaultAsync();
        var removed = await db.Invitations
            .Where(i => i.Id == invitationId && i.OrganizationId == organizationId && i.AcceptedUtc == null)
            .ExecuteDeleteAsync();
        if (removed > 0)
        {
            await audit.RecordAsync(organizationId, AuditActions.InvitationRevoked, email);
        }
    }

    public async Task<InvitationView?> GetAsync(string token)
    {
        var hash = Hash(token);
        await using var db = await dbFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        return await db.Invitations
            .Where(i => i.TokenHash == hash)
            .Select(i => new InvitationView(i.OrganizationId, i.Organization.Name, i.Email, i.Role, i.ExpiresUtc <= now, i.AcceptedUtc != null))
            .FirstOrDefaultAsync();
    }

    /// <summary>Accepts an invitation for the signed-in user, whose email must match the invited address.</summary>
    public async Task<AcceptResult> AcceptAsync(string token, string userId)
    {
        var hash = Hash(token);
        await using var db = await dbFactory.CreateDbContextAsync();

        var invitation = await db.Invitations.FirstOrDefaultAsync(i => i.TokenHash == hash);
        if (invitation is null)
        {
            return AcceptResult.NotFound;
        }
        if (invitation.AcceptedUtc is not null)
        {
            return AcceptResult.AlreadyAccepted;
        }
        if (invitation.ExpiresUtc <= DateTime.UtcNow)
        {
            return AcceptResult.Expired;
        }

        var user = await db.Users.FirstAsync(u => u.Id == userId);
        if (!string.Equals(user.Email, invitation.Email, StringComparison.OrdinalIgnoreCase))
        {
            return AcceptResult.EmailMismatch;
        }

        var alreadyMember = await db.OrganizationMembers
            .AnyAsync(m => m.OrganizationId == invitation.OrganizationId && m.UserId == userId);
        if (!alreadyMember)
        {
            db.OrganizationMembers.Add(new OrganizationMember
            {
                OrganizationId = invitation.OrganizationId,
                UserId = userId,
                Role = invitation.Role,
            });
        }

        invitation.AcceptedUtc = DateTime.UtcNow;
        user.CurrentOrganizationId = invitation.OrganizationId;
        await db.SaveChangesAsync();
        await audit.RecordAsync(invitation.OrganizationId, AuditActions.MemberJoined, user.Email);
        await notifications.NotifyAdminsAsync(invitation.OrganizationId, NotificationKinds.MemberJoined, user.Email, "app/members", exceptUserId: userId);
        return AcceptResult.Accepted;
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
