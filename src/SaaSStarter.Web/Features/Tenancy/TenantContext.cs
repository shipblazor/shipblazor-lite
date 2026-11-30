using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Data;

namespace SaaSStarter.Web.Features.Tenancy;

/// <summary>
/// Per-request (or per-circuit) view of "who is signed in and which organization are they in".
/// Use it from Blazor components. Get tenant-scoped data through <see cref="CreateDbContextAsync"/>.
/// </summary>
public sealed class TenantContext(
    AuthenticationStateProvider authStateProvider,
    OrganizationService organizations,
    IDbContextFactory<ApplicationDbContext> dbFactory)
{
    private Membership? current;
    private bool loaded;

    public async Task<string?> GetUserIdAsync()
    {
        var state = await authStateProvider.GetAuthenticationStateAsync();
        return state.User.FindFirstValue(ClaimTypes.NameIdentifier);
    }

    /// <summary>The active organization, or null if the user is signed out or has none yet.</summary>
    public async Task<Membership?> GetCurrentAsync()
    {
        if (!loaded)
        {
            var userId = await GetUserIdAsync();
            current = userId is null ? null : await organizations.GetCurrentAsync(userId);
            loaded = true;
        }
        return current;
    }

    public async Task<IReadOnlyList<Membership>> GetMembershipsAsync()
    {
        var userId = await GetUserIdAsync();
        return userId is null ? [] : await organizations.GetMembershipsAsync(userId);
    }

    public async Task<bool> HasRoleAsync(OrgRole minimum)
        => (await GetCurrentAsync())?.Role >= minimum;

    /// <summary>
    /// A DbContext locked to the current organization. Queries on tenant entities only see
    /// this organization's rows; saves can only touch this organization's rows. Dispose it after use.
    /// </summary>
    public async Task<ApplicationDbContext> CreateDbContextAsync()
    {
        var tenant = await GetCurrentAsync()
            ?? throw new InvalidOperationException("No current organization. Send the user to /onboarding first.");

        var db = await dbFactory.CreateDbContextAsync();
        db.TenantId = tenant.OrganizationId;
        return db;
    }

    public async Task<Membership> CreateOrganizationAsync(string name)
    {
        var userId = await GetUserIdAsync() ?? throw new InvalidOperationException("Not signed in.");
        current = await organizations.CreateAsync(userId, name);
        loaded = true;
        return current;
    }
}
