#!/usr/bin/env bash
# Adds an EF Core migration for every supported database (SQLite, PostgreSQL, SQL Server).
# Usage: bash scripts/add-migration.sh AddInvoices
set -euo pipefail
name="${1:?Usage: $0 <MigrationName>}"
cd "$(dirname "$0")/.."
project=src/SaaSStarter.Web

dotnet tool restore >/dev/null
dotnet restore $project >/dev/null
dotnet ef migrations add "$name" --project $project --context SqliteApplicationDbContext \
  --output-dir Data/Migrations/Sqlite
dotnet ef migrations add "$name" --project $project --context PostgresApplicationDbContext \
  --output-dir Data/Migrations/Postgres -- --Database:Provider=Postgres "--ConnectionStrings:DefaultConnection=Host=localhost"
dotnet ef migrations add "$name" --project $project --context SqlServerApplicationDbContext \
  --output-dir Data/Migrations/SqlServer -- --Database:Provider=SqlServer "--ConnectionStrings:DefaultConnection=Server=localhost"
echo "Added migration '$name' for SQLite, PostgreSQL and SQL Server."
