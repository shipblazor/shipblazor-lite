# Multi-tenancy

## Concepts

- An **organization** is a tenant: one customer company or team. Users can belong to several.
- A **membership** links a user to an organization with a role: **Owner** (creator; can't be removed),
  **Admin** (manages members and settings) or **Member**.
- The **current organization** is remembered per user (`ApplicationUser.CurrentOrganizationId`) and changed with the sidebar switcher.
- New users without an organization are sent to `/onboarding` to create one.

## How isolation works

Any entity that implements `ITenantEntity` (it has a `Guid OrganizationId`) is protected by `ApplicationDbContext`:

1. **Reads:** a global query filter adds `WHERE OrganizationId = <current org>` to every query, including
   `ExecuteUpdate`/`ExecuteDelete`. With no current organization, queries return nothing.
2. **Inserts:** new rows get the current `OrganizationId` stamped on `SaveChanges`.
3. **Writes:** saving a row that belongs to another organization throws an exception.

The current organization is set on the context by `TenantContext.CreateDbContextAsync()`:

```razor
@inject TenantContext Tenant

@code {
    protected override async Task OnInitializedAsync()
    {
        await using var db = await Tenant.CreateDbContextAsync();
        projects = await db.Projects.ToListAsync(); // only this organization's projects
    }
}
```

### Rules to keep it safe

- **Get tenant data through `TenantContext.CreateDbContextAsync()`.** A context from the raw
  `IDbContextFactory<ApplicationDbContext>` has no organization set, so tenant tables return nothing (it fails closed).
- **Don't use `IgnoreQueryFilters()`** on tenant entities in customer-facing code.
- **Check roles on the server** in the handler, not only by hiding buttons:
  `if (!await Tenant.HasRoleAsync(OrgRole.Admin)) return;`
- Raw SQL (`FromSql`, `ExecuteSql`) bypasses filters. Add the `OrganizationId` condition yourself.
- Trusted system code that writes rows for many organizations at once (an import job, a data migration) can
  set `db.AllowCrossTenantWrites = true` on its own context. Every new row must still say which organization it
  belongs to. Never set it in code that handles a customer's request.
- `Organization`, `OrganizationMember` and `Invitation` are not tenant entities (they're looked up across tenants
  by design) and are only used inside `OrganizationService`, `InvitationService`.

## Useful APIs

| API | Use |
|---|---|
| `TenantContext.GetCurrentAsync()` | Current organization, name and the user's role, or `null` |
| `TenantContext.HasRoleAsync(OrgRole.Admin)` | Role check (Owner counts as Admin) |
| `TenantContext.CreateDbContextAsync()` | DbContext locked to the current organization |
| `TenantContext.GetMembershipsAsync()` | All organizations of the signed-in user |
| `OrganizationService` | Create, switch, list members, remove members (takes explicit ids; usable from endpoints and jobs) |
| `InvitationService` | Invite, list pending, revoke, accept |

In minimal API endpoints or background jobs, there's no Blazor authentication state, so use `OrganizationService`
with an explicit user id (see `TenancyEndpoints.cs`), and set `db.TenantId` yourself on a context from the factory.

## Invitations

Admins invite by email and role from **Members**. The email contains a link to `/invite/{token}`:

- Only a SHA-256 hash of the token is stored.
- Links expire after 7 days and work once.
- The signed-in user's email must match the invited address.
- Visitors without an account can register from the page.
- Re-inviting an address replaces its previous invitation.
