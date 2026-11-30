using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Data;

namespace SaaSStarter.Web.Features.Audit;

/// <summary>
/// One line in an organization's activity log: who did what, to what, when.
/// OrganizationId is null for events outside any organization (e.g. support sign-ins by the product owner).
/// </summary>
public class AuditEvent
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid? OrganizationId { get; set; }

    [MaxLength(450)]
    public string? ActorUserId { get; set; }

    /// <summary>Email of whoever did it; null for the system (background jobs).</summary>
    [MaxLength(256)]
    public string? ActorEmail { get; set; }

    /// <summary>Set when the product owner acted while signed in as this user (support mode).</summary>
    [MaxLength(256)]
    public string? ImpersonatorEmail { get; set; }

    /// <summary>A stable code, e.g. "member.invited". See <see cref="AuditActions"/>.</summary>
    [MaxLength(64)]
    public required string Action { get; set; }

    /// <summary>What it was done to: an email, a project name...</summary>
    [MaxLength(256)]
    public string? Target { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public static class AuditActions
{
    public const string OrganizationCreated = "org.created";
    public const string OrganizationRenamed = "org.renamed";
    public const string OwnershipTransferred = "org.ownership_transferred";
    public const string MemberInvited = "member.invited";
    public const string InvitationRevoked = "invitation.revoked";
    public const string MemberJoined = "member.joined";
    public const string MemberRemoved = "member.removed";
    public const string MemberLeft = "member.left";
    public const string ProjectCreated = "project.created";
    public const string ProjectDeleted = "project.deleted";
    public const string DataExported = "org.exported";
}

/// <summary>
/// Records audit events. The actor is taken from the signed-in user automatically
/// (including support mode), so callers only say what happened.
/// </summary>
public sealed class AuditLog(IDbContextFactory<ApplicationDbContext> dbFactory, IHttpContextAccessor accessor)
{
    public const string ImpersonatorEmailClaim = "impersonator_email";
    public const string ImpersonatorIdClaim = "impersonator_id";

    public async Task RecordAsync(Guid? organizationId, string action, string? target = null)
    {
        var user = accessor.HttpContext?.User;
        var signedIn = user?.Identity?.IsAuthenticated == true;

        await using var db = await dbFactory.CreateDbContextAsync();
        db.AuditEvents.Add(new AuditEvent
        {
            OrganizationId = organizationId,
            ActorUserId = signedIn ? user!.FindFirstValue(ClaimTypes.NameIdentifier) : null,
            ActorEmail = signedIn ? user!.Identity!.Name : null,
            ImpersonatorEmail = user?.FindFirstValue(ImpersonatorEmailClaim),
            Action = action,
            Target = target is { Length: > 256 } ? target[..256] : target,
        });
        await db.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<AuditEvent>> GetAsync(Guid? organizationId, int take = 200, bool allOrganizations = false)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var query = db.AuditEvents.AsNoTracking();
        if (!allOrganizations)
        {
            query = query.Where(e => e.OrganizationId == organizationId);
        }
        return await query.OrderByDescending(e => e.CreatedUtc).Take(take).ToListAsync();
    }
}
