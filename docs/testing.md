# Testing

`tests/SaaSStarter.Tests` holds xUnit integration tests that start the real app in memory with
`WebApplicationFactory`, each test class on its own fresh database:

| Area | What's checked |
|---|---|
| Tenant isolation | Queries only see the current organization; new rows are stamped; cross-organization writes are refused; bulk updates and deletes stay inside the organization; no organization means no rows |
| Membership | Invitations give the right role, only work for the invited address and only once; nobody can switch into an organization they don't belong to; the owner can't leave without handing over ownership |

```bash
dotnet test                                    # or Terminal → Run Task → test in VS Code
```

They run on SQLite by default. To run them on PostgreSQL, set `TEST_POSTGRES` to a connection string without a
database name; each test class creates its own database and drops it afterwards:

```bash
TEST_POSTGRES="Host=localhost;Username=postgres;Password=postgres" dotnet test
```

`.github/workflows/ci.yml` runs the tests on both databases, and builds the Docker image, on every push and pull
request. Add tests for your own features next to these: `factory.CreateTenantAsync()` gives you a user and an
organization, and `factory.TenantDbAsync(organizationId)` a database context scoped to it.
