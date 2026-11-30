using System.ComponentModel.DataAnnotations;
using SaaSStarter.Web.Features.Tenancy;

namespace SaaSStarter.Web.Features.Projects;

/// <summary>
/// Sample tenant-owned entity. Copy this pattern for your own product's data:
/// implement <see cref="ITenantEntity"/> and add a DbSet — isolation is automatic.
/// </summary>
public class Project : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid OrganizationId { get; set; }

    [MaxLength(200)]
    public required string Name { get; set; }

    /// <summary>Free-text notes about the project.</summary>
    [MaxLength(8000)]
    public string? Notes { get; set; }

    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
