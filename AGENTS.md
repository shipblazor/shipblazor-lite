# Instructions for AI coding assistants

This file tells GitHub Copilot, Claude Code, Cursor, Codex and other coding agents how this codebase works and which
rules keep it safe. Humans: the same rules apply to you; `docs/` has the longer explanations.

## What this is

ShipBlazor Lite: a multi-tenant SaaS starter on **.NET 10 and Blazor** (static server-side rendering with plain HTML
forms, ASP.NET Core Identity, EF Core). Customers belong to **organizations**; almost all data belongs to one
organization and must never be visible to another. Roles, invitations, an activity log, notifications, transactional
email and light/dark themes are built in.

## Commands

| Task | Command |
|---|---|
| Run | `dotnet run --project src/SaaSStarter.Web` (emails appear at `/dev/emails` in Development) |
| Build | `dotnet build SaaSStarter.slnx` |
| Integration tests (run after every change) | `dotnet test` |
| Add a migration for all three databases | `bash scripts/add-migration.sh AddInvoices` (Windows: `pwsh scripts/add-migration.ps1 AddInvoices`) |

## Layout

- `src/SaaSStarter.Web/Features/<Name>/`: one folder per feature with its entity, service and `Pages/`.
  `Features/Projects` is the reference example to copy.
- `src/SaaSStarter.Web/Data/`: `ApplicationDbContext` (tenant filters and write protection), provider subclasses,
  and migrations in `Migrations/Sqlite`, `Migrations/Postgres`, `Migrations/SqlServer`.
- `src/SaaSStarter.Web/Components/`: layouts, shared UI in `Ui/` (Icon, PageHeader, EmptyState, Avatar...),
  Identity account pages in `Account/`.
- `tests/SaaSStarter.Tests/`: xUnit integration tests using `WebApplicationFactory` (`AppFactory`, `TestData`).
- `docs/`: one guide per area. Read the relevant one before changing an area.

## Rules that must not be broken

### Tenant isolation
1. Every table that belongs to an organization has an entity implementing `ITenantEntity` (`Guid OrganizationId`).
   `ApplicationDbContext` filters queries by `TenantId`, stamps new rows and **throws** on writes to another
   organization's rows. Don't work around this.
2. Get tenant data through `TenantContext.CreateDbContextAsync()` in pages, or a context from
   `IDbContextFactory<ApplicationDbContext>` with `db.TenantId = organizationId` set in services.
3. Never use `IgnoreQueryFilters()` on tenant entities in code that handles a customer request. It's only for
   background workers. `AllowCrossTenantWrites` is only for seeding and imports.
4. `ExecuteUpdate`/`ExecuteDelete` are narrowed by the tenant filter but skip the `SaveChanges` write check, and raw
   SQL or `IgnoreQueryFilters()` skip the filter entirely: in those, always filter by `OrganizationId` yourself.
5. Look things up by id inside the tenant-filtered context, so another organization's id simply isn't found (404),
   never "found but forbidden". Never accept an organization id from user input.

### Authorization
6. Check roles on the server in the handler (`current.Role >= OrgRole.Admin` or `Tenant.HasRoleAsync`), not only by
   hiding buttons.

### Side effects
7. Customer-visible changes are recorded in the activity log with `AuditLog.RecordAsync`. Add new action names to
   `AuditActions` and a sentence to `AuditText.razor`.

### Database
8. Every model change needs a migration for **all three** providers: use `scripts/add-migration`. Never edit
   `*ModelSnapshot.cs` by hand, and never generate a migration for only one provider.
9. Primary keys are `Guid.CreateVersion7()`. Store times in UTC (`DateTime.UtcNow`, names ending in `Utc`).

### UI
10. Pages are static SSR. Forms are `EditForm` with a `FormName`, or `<form method="post" @onsubmit=... @formname=...>`
    with `<AntiforgeryToken />`. Add `@rendermode InteractiveServer` only when a page truly needs live interactivity.
11. Every user-visible string goes through `@L["English text"]` (or `L[...]` in code), so the app can be translated.
12. Use logical CSS properties (`margin-inline-start`, `padding-inline`) and the design tokens in `wwwroot/app.css`
    (`var(--brand)`, `var(--ink-2)`, `var(--line)`...), not raw colors.
13. Icons come from `Components/Ui/Icon.razor` (Lucide). Add a new one by copying Lucide's inner SVG into `Paths`.
14. Results of an action: `<div data-toast class="alert alert-success">`. Destructive actions: add `data-confirm`,
    `data-confirm-text`, `data-confirm-ok` and `data-confirm-kind="danger"` to the form. Don't use
    `alert()`/`confirm()` or add UI libraries; see `docs/ui-patterns.md`.

### General
15. Don't add NuGet or npm packages without a clear reason; prefer what ASP.NET Core already provides.
16. Secrets never go in `appsettings.json`: user secrets locally, environment variables in production.
17. Write or update integration tests in `tests/SaaSStarter.Tests` for every feature and bug fix. Use
    `factory.CreateTenantAsync()` for a user and organization, and always test that another organization can't read
    or change the data.

## Recipes

- **New feature:** follow `docs/building-your-product.md` (entity implementing `ITenantEntity`, `DbSet`,
  `scripts/add-migration`, a page under `Features/<Name>/Pages`, a sidebar link in `NavMenu.razor`, tests).
- **Background work:** add to `MaintenanceWorker.RunOnceAsync` for daily jobs, or a `BackgroundService` like
  `EmailDeliveryWorker` (claim rows with `ExecuteUpdate` so several instances don't double-process).
- **Notification:** add a kind to `NotificationKinds`, a sentence to `NotificationText.razor`, and call
  `NotificationService.NotifyAdminsAsync` or `NotifyUserAsync`.
- **Setting:** add it to the options class and `appsettings.json`, and document it in `docs/configuration.md`.
