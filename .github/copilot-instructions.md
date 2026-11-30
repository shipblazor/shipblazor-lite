# Copilot instructions

Read and follow `AGENTS.md` at the root of the repository: it describes the architecture, the commands and the rules
that keep customers' data separate. The essentials:

- Multi-tenant .NET 10 Blazor app (static SSR, plain HTML forms, EF Core). Organization-owned entities implement
  `ITenantEntity`; `ApplicationDbContext` filters by `TenantId` and refuses cross-organization writes. Never bypass it
  with `IgnoreQueryFilters()` in request-handling code, and never take an organization id from user input.
- Pages get data through `TenantContext.CreateDbContextAsync()`; services set `db.TenantId` explicitly.
- Check roles on the server (`OrgRole`, `Tenant.HasRoleAsync`).
- Record customer-visible changes with `AuditLog.RecordAsync`.
- Model changes: `bash scripts/add-migration.sh <Name>` (all three databases).
- UI text through `@L["..."]`; logical CSS properties; design tokens from `wwwroot/app.css`; icons from
  `Components/Ui/Icon.razor`; `data-toast` for results and `data-confirm` for destructive actions.
- Add integration tests in `tests/SaaSStarter.Tests` (`factory.CreateTenantAsync()`), including that another
  organization can't see the data. Run `dotnet test`.
