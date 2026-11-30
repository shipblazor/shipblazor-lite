# Getting started

## 1. Run the app

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Any editor works; VS Code is set up for you.

- **Quickest:** double-click `start.cmd` (Windows) or run `bash start.sh` (macOS, Linux). Your browser opens the
  sign-up page when the app is ready.
- **VS Code:** open the folder, accept the recommended extensions, press **F5**. For hot reload, use
  **Terminal → Run Task → `watch (hot reload)`**.
- **Visual Studio / Rider:** open `SaaSStarter.slnx` and run `SaaSStarter.Web`.
- **Command line:** `dotnet run --project src/SaaSStarter.Web`

The first run creates `src/SaaSStarter.Web/Data/app.db` (SQLite) and applies migrations automatically.

## 2. Take the tour (5 minutes)

1. **Register** at `/Account/Register`. While you develop, emails aren't sent: open **Email outbox** (`/dev/emails`)
   and click the confirmation link.
2. **Log in.** You're asked to create your organization.
3. **Projects:** add a few. This is the sample feature that shows how tenant data works.
4. **Members:** invite a second email address. Open the Email outbox, copy the invitation link,
   open it in a private window, register with that address and accept.
5. **Isolation:** the second user creates their own organization. Their projects never show up in yours,
   and the switcher at the top of the sidebar moves between both organizations.
6. **Activity:** as an owner or admin, see who did what at `/app/activity`.
7. **Themes:** open the account menu (bottom of the sidebar) and try dark mode. `Ctrl+B` folds the menu away.

## 3. Make it yours

1. Set your brand in `Site` in `appsettings.json` and replace `wwwroot/og-image.png`.
2. Rewrite the landing page copy in `Components/Pages/Home.razor`.
3. Build your first feature: follow [Building your product](building-your-product.md).
4. Deploy with Docker: `docker compose up --build` runs the production build locally with PostgreSQL.

## How the app is organized

Each feature lives in `Features/<Name>/` with its entities, services and pages together.
Pages are rendered on the server (static server-side rendering) with plain HTML forms, which keeps them fast,
SEO-friendly and simple. Add `@rendermode InteractiveServer` to any page or component that needs live interactivity.

| Path | Who can open it |
|---|---|
| `/`, `/blog`, `/terms`, `/privacy` | Everyone |
| `/app`, `/app/projects`, `/app/members`, `/app/settings` | Signed-in users with an organization |
| `/app/activity` | Owners and admins |
| `/dev/emails` | Development only, when no SMTP server is configured |
