using System.ComponentModel.DataAnnotations;
using SaaSStarter.Web.Data;

namespace SaaSStarter.Web.Features.Tenancy;

/// <summary>
/// A tenant. Every customer company (or team) that signs up gets one.
/// All tenant-owned data carries an OrganizationId (see <see cref="ITenantEntity"/>).
/// </summary>
public class Organization
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    [MaxLength(100)]
    public required string Name { get; set; }

    /// <summary>URL-friendly unique name, e.g. "acme-inc". Useful for subdomains later.</summary>
    [MaxLength(100)]
    public required string Slug { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public List<OrganizationMember> Members { get; set; } = [];
}

/// <summary>An emailed invitation to join an organization. Only a hash of the token is stored.</summary>
public class Invitation
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    [MaxLength(256)]
    public required string Email { get; set; }

    public OrgRole Role { get; set; } = OrgRole.Member;

    [MaxLength(64)]
    public required string TokenHash { get; set; }

    [MaxLength(450)]
    public required string InvitedByUserId { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow.AddDays(7);

    public DateTime? AcceptedUtc { get; set; }
}

public enum OrgRole
{
    Member = 0,
    Admin = 1,
    Owner = 2,
}

/// <summary>Links a user to an organization with a role. A user can belong to many organizations.</summary>
public class OrganizationMember
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    [MaxLength(450)]
    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public OrgRole Role { get; set; } = OrgRole.Member;

    public DateTime JoinedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Implement this on any entity that belongs to a single organization.
/// The DbContext then automatically:
///  - filters every query to the current organization, and
///  - stamps OrganizationId on new rows and blocks writes to other organizations' rows.
/// </summary>
public interface ITenantEntity
{
    Guid OrganizationId { get; set; }
}
