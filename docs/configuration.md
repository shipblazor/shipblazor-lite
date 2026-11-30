# Configuration

Settings live in `src/SaaSStarter.Web/appsettings.json`. Keep secrets out of that file:

- **Locally:** user secrets, e.g. `dotnet user-secrets --project src/SaaSStarter.Web set "Email:Smtp:Password" "..."`
- **In production:** environment variables, where `:` becomes `__`, e.g. `Email__Smtp__Password`.
  Array items use an index: `Localization__Cultures__0`.

| Setting | Default | What it does |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | SQLite file | Database connection string |
| `Database:Provider` | `Sqlite` | `Sqlite`, `Postgres` or `SqlServer` |
| `Database:MigrateOnStartup` | `false` | Apply migrations at startup outside Development (always on in Development) |
| `Site:Name` | your project name | Product name in titles, emails and the footer |
| `Site:Tagline`, `Site:Description` | | Landing page hero and default meta description |
| `Site:BaseUrl` | request URL | Public URL for canonical links and the sitemap, e.g. `https://www.example.com` |
| `Site:SocialImage` | `/og-image.png` | Default image for social sharing cards (1200×630) |
| `Site:TwitterHandle` | | Adds `twitter:site` |
| `Site:SupportEmail`, `Site:CompanyName` | | Footer and legal pages |
| `Localization:Cultures` | `["en"]` | Languages offered (first = default). See [Languages and themes](languages-and-themes.md) |
| `Email:FromAddress`, `Email:FromName` | | Sender of all emails |
| `Email:Smtp:Host` | empty | SMTP server. Empty = development outbox (Development only) |
| `Email:Smtp:Port` | `587` | SMTP port |
| `Email:Smtp:Username`, `Email:Smtp:Password` | | SMTP credentials (**secret**) |
| `Email:Smtp:UseStartTls` | `true` | Use STARTTLS |

## Required in production

Outside Development the app won't start without `Email:Smtp:Host`. You'll also want `Database:Provider`,
the connection string and `Site:BaseUrl`, and `Database:MigrateOnStartup=true` unless you apply migrations yourself.
