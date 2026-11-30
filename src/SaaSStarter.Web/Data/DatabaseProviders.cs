using Microsoft.EntityFrameworkCore;

namespace SaaSStarter.Web.Data;

// One subclass per database provider. Each has its own migrations folder (Data/Migrations/<Provider>),
// generated with:  dotnet ef migrations add <Name> --context <Provider>ApplicationDbContext
//                  --output-dir Data/Migrations/<Provider> -- --Database:Provider=<Provider>

public sealed class SqliteApplicationDbContext(DbContextOptions<SqliteApplicationDbContext> options)
    : ApplicationDbContext(options);

public sealed class PostgresApplicationDbContext(DbContextOptions<PostgresApplicationDbContext> options)
    : ApplicationDbContext(options);

public sealed class SqlServerApplicationDbContext(DbContextOptions<SqlServerApplicationDbContext> options)
    : ApplicationDbContext(options);

public enum DatabaseProvider { Sqlite, Postgres, SqlServer }

public static class DatabaseServiceCollectionExtensions
{
    /// <summary>
    /// Registers the database chosen by Database:Provider (Sqlite, Postgres or SqlServer) using
    /// ConnectionStrings:DefaultConnection. App code only ever asks for ApplicationDbContext or
    /// IDbContextFactory&lt;ApplicationDbContext&gt;.
    /// </summary>
    public static DatabaseProvider AddAppDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration.GetValue("Database:Provider", DatabaseProvider.Sqlite);
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        switch (provider)
        {
            case DatabaseProvider.Postgres:
                Register<PostgresApplicationDbContext>(services, o => o.UseNpgsql(connectionString));
                break;
            case DatabaseProvider.SqlServer:
                Register<SqlServerApplicationDbContext>(services, o => o.UseSqlServer(connectionString));
                break;
            default:
                Register<SqliteApplicationDbContext>(services, o => o.UseSqlite(connectionString));
                break;
        }

        return provider;
    }

    private static void Register<TContext>(IServiceCollection services, Action<DbContextOptionsBuilder> configure)
        where TContext : ApplicationDbContext
    {
        // A factory (not one shared context) is the safe pattern for Blazor Server.
        // This also registers TContext itself as a scoped service.
        services.AddDbContextFactory<TContext>(configure);

        services.AddSingleton<IDbContextFactory<ApplicationDbContext>>(sp =>
            new FactoryAdapter<TContext>(sp.GetRequiredService<IDbContextFactory<TContext>>()));
        services.AddScoped<ApplicationDbContext>(sp => sp.GetRequiredService<TContext>());
    }

    private sealed class FactoryAdapter<TContext>(IDbContextFactory<TContext> inner) : IDbContextFactory<ApplicationDbContext>
        where TContext : ApplicationDbContext
    {
        public ApplicationDbContext CreateDbContext() => inner.CreateDbContext();

        public async Task<ApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => await inner.CreateDbContextAsync(cancellationToken);
    }
}
