# ShipBlazor Lite

**A free, open-source starter for multi-tenant SaaS on .NET 10 and Blazor.**
Sign-in, organizations, roles, invitations and tenant data isolation are built and tested, so you can start on the
part of your product that customers pay for.

[![CI](https://github.com/shipblazor/shipblazor-lite/actions/workflows/ci.yml/badge.svg)](https://github.com/shipblazor/shipblazor-lite/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

![The dashboard of an organization](docs/images/dashboard.png)

## What's included

- **Accounts:** sign-up, email confirmation, password reset, two-factor authentication and passkeys (ASP.NET Core Identity)
- **Organizations:** every customer gets a private workspace; people can belong to several and switch between them
- **Roles:** Owner, Admin and Member, checked on the server; ownership transfer
- **Email invitations:** invite by email and role, 7-day single-use links, revoke, works for new and existing users
- **Automatic data isolation:** entities that implement `ITenantEntity` are filtered, stamped and write-protected per organization in the `DbContext`, so a forgotten `Where` can't leak data
- **Activity log** per organization, and **in-app notifications** with an unread count
- **Transactional email** through any SMTP provider, sent from a durable queue with retries, plus a development outbox at `/dev/emails`
- **Privacy tools:** organization data export, account deletion that handles owned organizations, organization deletion
- **Marketing site:** landing page, Markdown blog, terms and privacy pages, with SEO tags, `sitemap.xml` and `robots.txt`
- **Light and dark themes**, a collapsible sidebar, pop-up notifications and confirmation dialogs, with no JavaScript framework
- **Three databases:** SQLite, PostgreSQL or SQL Server, switched with one setting, with migrations for each
- **Docker** and `docker compose` (PostgreSQL and Mailpit)
- **Integration tests** with `WebApplicationFactory` on SQLite and PostgreSQL, and a GitHub Actions workflow
- **Instructions for AI coding assistants:** `AGENTS.md`, `CLAUDE.md` and Copilot instructions teach Copilot, Claude Code and Cursor the architecture and the isolation rules

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
git clone https://github.com/shipblazor/shipblazor-lite.git
cd shipblazor-lite
dotnet run --project src/SaaSStarter.Web
```

Or double-click `start.cmd` on Windows (`bash start.sh` on macOS and Linux). Open the sign-up page, then confirm
your email from **Email outbox** in the sidebar: nothing is really sent while you develop.

## How tenant isolation works

Organization-owned data implements one interface:

```csharp
public class Project : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrganizationId { get; set; }   // filled in automatically
    public required string Name { get; set; }
}
```

`ApplicationDbContext` then does three things for every such entity:

1. **Filters reads** with a global query filter, `OrganizationId == TenantId`. With no current organization, queries
   return nothing (fail closed).
2. **Stamps new rows** with the current organization when they're saved.
3. **Refuses writes** to rows that belong to another organization, by throwing in `SaveChanges`.

Pages get a context scoped to the signed-in user's current organization with `Tenant.CreateDbContextAsync()`. Looking
up another organization's record by id simply finds nothing. The tests in `tests/SaaSStarter.Tests` check all of this
on SQLite and PostgreSQL. More detail: [docs/multi-tenancy.md](docs/multi-tenancy.md).

## Screens

| Members and invitations | Activity log | Dark theme |
|---|---|---|
| ![Members](docs/images/members.png) | ![Activity](docs/images/activity.png) | ![Dark theme](docs/images/dashboard-dark.png) |

## Documentation

[Getting started](docs/getting-started.md) ·
[Building your product](docs/building-your-product.md) ·
[Multi-tenancy](docs/multi-tenancy.md) ·
[Configuration](docs/configuration.md) ·
[Databases](docs/databases.md) ·
[Email](docs/email.md) ·
[Testing](docs/testing.md)

## Need billing, an API and AI too?

**[ShipBlazor Pro](https://shipblazor.github.io)** is the complete kit, built on this same codebase:

| | Lite (free) | Pro |
|---|:---:|:---:|
| Accounts, organizations, roles, invitations | ✓ | ✓ |
| Tenant data isolation and tests | ✓ | ✓ |
| Activity log, notifications, email queue | ✓ | ✓ |
| Light and dark themes, marketing site, SEO | ✓ | ✓ |
| Stripe billing: plans, trials, yearly prices, promo codes, customer portal |  | ✓ |
| Plan limits and usage meters |  | ✓ |
| Public REST API with per-organization keys and rate limits |  | ✓ |
| Signed outgoing webhooks with retries and a delivery log |  | ✓ |
| AI features metered per plan (OpenAI, Azure OpenAI, Ollama) |  | ✓ |
| File uploads (local or Azure Blob Storage) |  | ✓ |
| Admin area: revenue, customers, "log in as" for support |  | ✓ |
| Google and Microsoft sign-in |  | ✓ |
| Arabic, French and Spanish with right-to-left layout |  | ✓ |
| Feature generator: entity, pages, API, webhooks and tests in one command |  | ✓ |
| Sample data, live demo mode, .NET Aspire, one-command Azure deployment |  | ✓ |

[Try the live demo](https://shipblazor-demo.happycliff-c6fe1d11.northeurope.azurecontainerapps.io/) ·
[Watch the 2-minute tour](https://youtu.be/yN1an3HfwqA) ·
[See pricing](https://shipblazor.github.io/#pricing)

## Contributing

Issues and pull requests are welcome. Please run `dotnet test` before opening a pull request.

## License

[MIT](LICENSE.md). Use it for anything, including commercial products.
