using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SaaSStarter.Web.Data;
using SaaSStarter.Web.Features.Tenancy;

namespace SaaSStarter.Tests;

/// <summary>
/// Starts the real app in memory with its own SQLite database, so test classes
/// never see each other's data. Override <see cref="Settings"/> to change configuration.
/// </summary>
public class AppFactory : WebApplicationFactory<Program>
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "saasstarter-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Set TEST_POSTGRES to a PostgreSQL connection string without a database name
    /// (e.g. "Host=localhost;Username=postgres;Password=postgres") to run every test against PostgreSQL.
    /// Each test class gets its own database, dropped afterwards. CI does this; locally SQLite is used.
    /// </summary>
    private static readonly string? Postgres = Environment.GetEnvironmentVariable("TEST_POSTGRES");

    private readonly string databaseName = "saasstarter_test_" + Guid.NewGuid().ToString("N")[..12];

    protected virtual Dictionary<string, string?> Settings => new()
    {
        ["ConnectionStrings:DefaultConnection"] = Postgres is { Length: > 0 }
            ? $"{Postgres};Database={databaseName}"
            : $"Data Source={Path.Combine(folder, "app.db")}",
        ["Database:Provider"] = Postgres is { Length: > 0 } ? "Postgres" : "Sqlite",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(folder);
        builder.UseEnvironment("Development"); // migrations at startup and the development email outbox
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing); // stops the app and its background workers first
        if (disposing && Postgres is { Length: > 0 })
        {
            try
            {
                Npgsql.NpgsqlConnection.ClearAllPools();
                using var connection = new Npgsql.NpgsqlConnection($"{Postgres};Database=postgres");
                connection.Open();
                using var drop = connection.CreateCommand();
                drop.CommandText = $"DROP DATABASE IF EXISTS \"{databaseName}\" WITH (FORCE)";
                drop.ExecuteNonQuery();
            }
            catch (Exception)
            {
                // Best effort: CI throws the whole server away anyway.
            }
        }
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

/// <summary>Helpers that create the people and organizations a test needs, through the app's own services.</summary>
public static class TestData
{
    public sealed record Tenant(string UserId, string Email, Guid OrganizationId);

    public static async Task<Tenant> CreateTenantAsync(this AppFactory factory, string? name = null)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await users.CreateAsync(user, "Passw0rd!x");
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));

        var org = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(user.Id, name ?? "Org " + Guid.NewGuid().ToString("N")[..6]);
        return new Tenant(user.Id, email, org.OrganizationId);
    }

    /// <summary>Creates a confirmed user with the given email address and no organization.</summary>
    public static async Task<string> CreateUserAsync(this AppFactory factory, string email)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await users.CreateAsync(user, "Passw0rd!x");
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        return user.Id;
    }

    /// <summary>A database context scoped to one organization, the same way pages get one.</summary>
    public static async Task<ApplicationDbContext> TenantDbAsync(this AppFactory factory, Guid? organizationId)
    {
        var db = await factory.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        db.TenantId = organizationId;
        return db;
    }

    public static async Task<T> WithServiceAsync<T, TService>(this AppFactory factory, Func<TService, Task<T>> action) where TService : notnull
    {
        using var scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, int seconds = 10)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            if (await condition())
            {
                return true;
            }
            await Task.Delay(100);
        }
        return false;
    }
}
