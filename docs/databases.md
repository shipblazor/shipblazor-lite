# Databases

| Provider | Use it for | `Database:Provider` | Connection string example |
|---|---|---|---|
| SQLite | Local development, small single-server apps | `Sqlite` | `DataSource=Data/app.db;Cache=Shared` |
| PostgreSQL | Production (recommended; used by `docker-compose.yml`) | `Postgres` | `Host=...;Database=...;Username=...;Password=...;SSL Mode=Require` |
| SQL Server / Azure SQL | Production on Microsoft stacks | `SqlServer` | `Server=...;Database=...;User Id=...;Password=...;Encrypt=True` |

Each provider has its own DbContext subclass (`SqliteApplicationDbContext`, `PostgresApplicationDbContext`,
`SqlServerApplicationDbContext`) and its own migrations in `Data/Migrations/<Provider>`. Your code only ever uses
`ApplicationDbContext`.

## Changing the data model

After changing entities or `ApplicationDbContext`, add a migration for all three providers:

```bash
bash scripts/add-migration.sh AddInvoices     # macOS / Linux
./scripts/add-migration.ps1 AddInvoices    # Windows (PowerShell)
```

In VS Code: **Run Task → `ef: add migration (all databases)`**.

If you'll only ever use one database, you can delete the other providers' migration folders and context classes.

## Applying migrations

- **Development:** applied automatically at startup.
- **Production:** set `Database:MigrateOnStartup=true` (the Docker setup does), or apply them in your
  release pipeline with `dotnet ef database update --context PostgresApplicationDbContext`
  (pass the connection string with `-- --ConnectionStrings:DefaultConnection="..."`).
