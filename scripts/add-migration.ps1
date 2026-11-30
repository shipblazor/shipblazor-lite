# Adds an EF Core migration for every supported database (SQLite, PostgreSQL, SQL Server).
# Usage: ./scripts/add-migration.ps1 AddInvoices
param([Parameter(Mandatory = $true)][string]$Name)
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")
$project = "src/SaaSStarter.Web"

dotnet tool restore | Out-Null
dotnet restore $project | Out-Null
dotnet ef migrations add $Name --project $project --context SqliteApplicationDbContext --output-dir Data/Migrations/Sqlite
dotnet ef migrations add $Name --project $project --context PostgresApplicationDbContext --output-dir Data/Migrations/Postgres -- --Database:Provider=Postgres "--ConnectionStrings:DefaultConnection=Host=localhost"
dotnet ef migrations add $Name --project $project --context SqlServerApplicationDbContext --output-dir Data/Migrations/SqlServer -- --Database:Provider=SqlServer "--ConnectionStrings:DefaultConnection=Server=localhost"
Write-Host "Added migration '$Name' for SQLite, PostgreSQL and SQL Server."
