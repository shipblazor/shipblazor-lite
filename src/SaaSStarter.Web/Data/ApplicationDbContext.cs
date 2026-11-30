using System.Reflection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Features.Audit;
using SaaSStarter.Web.Features.Jobs;
using SaaSStarter.Web.Features.Notifications;
using SaaSStarter.Web.Features.Projects;
using SaaSStarter.Web.Features.Tenancy;

namespace SaaSStarter.Web.Data;

/// <summary>
/// The app's DbContext. The runtime type is one of the provider-specific subclasses in
/// DatabaseProviders.cs (each has its own migrations), but all code just uses ApplicationDbContext.
/// </summary>
public abstract class ApplicationDbContext(DbContextOptions options)
    : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
{
    /// <summary>
    /// The organization this context instance is scoped to. Set by <see cref="TenantContext"/>.
    /// When null, tenant-owned tables return no rows (fail closed).
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// For trusted system code only (sample data, imports, maintenance jobs) that writes rows for many
    /// organizations at once. Never set this in code that handles a customer's request.
    /// </summary>
    public bool AllowCrossTenantWrites { get; set; }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<EmailQueueItem> EmailQueue => Set<EmailQueueItem>();

    /// <summary>ASP.NET Core Data Protection keys, so sign-in cookies survive restarts and work across instances.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Organization>(e =>
        {
            e.HasIndex(o => o.Slug).IsUnique();
        });

        builder.Entity<Invitation>(e =>
        {
            e.HasIndex(i => i.TokenHash).IsUnique();
            e.HasIndex(i => i.OrganizationId);
            e.HasOne(i => i.Organization).WithMany()
                .HasForeignKey(i => i.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OrganizationMember>(e =>
        {
            e.HasIndex(m => new { m.OrganizationId, m.UserId }).IsUnique();
            e.HasOne(m => m.Organization).WithMany(o => o.Members)
                .HasForeignKey(m => m.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.User).WithMany()
                .HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Project>(e =>
        {
            e.HasIndex(p => p.OrganizationId);
            e.HasOne<Organization>().WithMany()
                .HasForeignKey(p => p.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AuditEvent>(e => e.HasIndex(a => new { a.OrganizationId, a.CreatedUtc }));
        builder.Entity<Notification>(e =>
        {
            e.HasIndex(n => new { n.UserId, n.ReadUtc });
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<EmailQueueItem>(e => e.HasIndex(q => new { q.SentUtc, q.NextAttemptUtc }));

        // Every ITenantEntity gets a query filter: OrganizationId == TenantId.
        var tenantTypes = builder.Model.GetEntityTypes()
            .Select(t => t.ClrType)
            .Where(t => typeof(ITenantEntity).IsAssignableFrom(t))
            .ToList();

        foreach (var type in tenantTypes)
        {
            ApplyTenantFilterMethod.MakeGenericMethod(type).Invoke(this, [builder]);
        }
    }

    private static readonly MethodInfo ApplyTenantFilterMethod =
        typeof(ApplicationDbContext).GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private void ApplyTenantFilter<T>(ModelBuilder builder) where T : class, ITenantEntity
        => builder.Entity<T>().HasQueryFilter(e => e.OrganizationId == TenantId);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenant();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceTenant();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Stamps new tenant rows and refuses writes that cross organizations.</summary>
    private void EnforceTenant()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (AllowCrossTenantWrites)
            {
                if (entry.Entity.OrganizationId == Guid.Empty)
                {
                    throw new InvalidOperationException($"New {entry.Entity.GetType().Name} rows need an OrganizationId.");
                }
                continue;
            }

            if (entry.State == EntityState.Added && entry.Entity.OrganizationId == Guid.Empty)
            {
                entry.Entity.OrganizationId = TenantId
                    ?? throw new InvalidOperationException("Cannot add tenant data without a current organization.");
            }

            var isWrite = entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted;
            if (isWrite && entry.Entity.OrganizationId != TenantId)
            {
                throw new InvalidOperationException(
                    $"Blocked a write to {entry.Entity.GetType().Name} belonging to another organization.");
            }
        }
    }
}
