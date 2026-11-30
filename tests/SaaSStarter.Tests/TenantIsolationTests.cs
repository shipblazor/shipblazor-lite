using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Features.Projects;

namespace SaaSStarter.Tests;

/// <summary>The guarantee everything else rests on: one organization can never see or change another's data.</summary>
public class TenantIsolationTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Queries_only_return_the_current_organizations_rows()
    {
        var acme = await factory.CreateTenantAsync();
        var globex = await factory.CreateTenantAsync();
        await using (var db = await factory.TenantDbAsync(acme.OrganizationId))
        {
            db.Projects.Add(new Project { Name = "Acme secret" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        await using (var db = await factory.TenantDbAsync(globex.OrganizationId))
        {
            db.Projects.Add(new Project { Name = "Globex plan" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var asGlobex = await factory.TenantDbAsync(globex.OrganizationId);
        var names = await asGlobex.Projects.Select(p => p.Name).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["Globex plan"], names);
    }

    [Fact]
    public async Task New_rows_are_stamped_with_the_current_organization()
    {
        var acme = await factory.CreateTenantAsync();
        await using var db = await factory.TenantDbAsync(acme.OrganizationId);
        var project = new Project { Name = "Stamped" };
        db.Projects.Add(project);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(acme.OrganizationId, project.OrganizationId);
    }

    [Fact]
    public async Task Writing_another_organizations_row_is_refused()
    {
        var acme = await factory.CreateTenantAsync();
        var globex = await factory.CreateTenantAsync();
        await using var db = await factory.TenantDbAsync(acme.OrganizationId);
        db.Projects.Add(new Project { Name = "Sneaky", OrganizationId = globex.OrganizationId });
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Contains("another organization", error.Message);
    }

    [Fact]
    public async Task Without_a_current_organization_nothing_is_returned()
    {
        var acme = await factory.CreateTenantAsync();
        await using (var db = await factory.TenantDbAsync(acme.OrganizationId))
        {
            db.Projects.Add(new Project { Name = "Hidden" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        await using var noTenant = await factory.TenantDbAsync(null);
        Assert.Empty(await noTenant.Projects.ToListAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Bulk_updates_and_deletes_only_touch_the_current_organization()
    {
        var acme = await factory.CreateTenantAsync();
        var globex = await factory.CreateTenantAsync();
        await using (var db = await factory.TenantDbAsync(acme.OrganizationId))
        {
            db.Projects.Add(new Project { Name = "Acme roadmap" });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var asGlobex = await factory.TenantDbAsync(globex.OrganizationId))
        {
            var ct = TestContext.Current.CancellationToken;
            Assert.Equal(0, await asGlobex.Projects.ExecuteUpdateAsync(s => s.SetProperty(p => p.Name, "Renamed"), ct));
            Assert.Equal(0, await asGlobex.Projects.ExecuteDeleteAsync(ct));
        }

        await using var asAcme = await factory.TenantDbAsync(acme.OrganizationId);
        Assert.Equal(["Acme roadmap"], await asAcme.Projects.Select(p => p.Name).ToListAsync(TestContext.Current.CancellationToken));
    }
}
