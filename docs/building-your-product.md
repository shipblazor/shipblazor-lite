# Building your product: adding an Invoices feature

The `Projects` feature (`Features/Projects`) is a complete working example to copy from. This guide builds an
Invoices feature by hand, so you understand every piece.

> ShipBlazor Pro adds a generator that does all of this, plus a REST API, webhook events and tests, with one
> command: `dotnet run scripts/add-feature.cs -- Invoice`. See [shipblazor.github.io](https://shipblazor.github.io).

## 1. The entity

`Features/Invoices/Invoice.cs`:

```csharp
using System.ComponentModel.DataAnnotations;
using SaaSStarter.Web.Features.Tenancy;

namespace SaaSStarter.Web.Features.Invoices;

public class Invoice : ITenantEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid OrganizationId { get; set; }          // filled in automatically
    [MaxLength(200)] public required string Customer { get; set; }
    public decimal Amount { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}
```

Implementing `ITenantEntity` is all it takes for the filtering, stamping and write protection described in
[Multi-tenancy](multi-tenancy.md).

## 2. Register it and migrate

In `Data/ApplicationDbContext.cs`:

```csharp
public DbSet<Invoice> Invoices => Set<Invoice>();
```

Optionally add an index and the cascade delete in `OnModelCreating`, following the `Project` example.
Then:

```bash
bash scripts/add-migration.sh AddInvoices
```

## 3. The page

`Features/Invoices/Pages/Invoices.razor`:

```razor
@page "/app/invoices"
@attribute [Authorize]
@using System.ComponentModel.DataAnnotations
@using SaaSStarter.Web.Features.Invoices
@inject TenantContext Tenant
@inject NavigationManager Navigation

<PageTitle>Invoices</PageTitle>
<h1>Invoices</h1>

<EditForm Model="Input" method="post" OnValidSubmit="AddAsync" FormName="add-invoice" class="row g-2 mb-4">
    <DataAnnotationsValidator />
    <div class="col-md-6"><InputText @bind-Value="Input.Customer" class="form-control" placeholder="Customer" /></div>
    <div class="col-md-3"><InputNumber @bind-Value="Input.Amount" class="form-control" /></div>
    <div class="col-md-3"><button class="btn btn-primary w-100">Add</button></div>
</EditForm>

<table class="table">
    @foreach (var invoice in invoices)
    {
        <tr><td>@invoice.Customer</td><td class="text-end">@invoice.Amount.ToString("C")</td></tr>
    }
</table>

@code {
    [SupplyParameterFromForm(FormName = "add-invoice")]
    private InvoiceInput Input { get; set; } = default!;
    private List<Invoice> invoices = [];

    protected override async Task OnInitializedAsync()
    {
        Input ??= new();
        if (await Tenant.GetCurrentAsync() is null) { Navigation.NavigateTo("onboarding"); return; }
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        await using var db = await Tenant.CreateDbContextAsync();
        invoices = await db.Invoices.OrderByDescending(i => i.CreatedUtc).ToListAsync();
    }

    private async Task AddAsync()
    {
        await using (var db = await Tenant.CreateDbContextAsync())
        {
            db.Invoices.Add(new Invoice { Customer = Input.Customer, Amount = Input.Amount });
            await db.SaveChangesAsync();
        }
        Input = new();
        await LoadAsync();
    }

    private sealed class InvoiceInput
    {
        [Required] public string Customer { get; set; } = "";
        [Range(0.01, 1_000_000)] public decimal Amount { get; set; }
    }
}
```

## 4. Add it to the menu

In `Components/Layout/NavMenu.razor`, copy the *Projects* link and point it at `app/invoices`.

## 5. Optional: restrict it by role

Put `if (!await Tenant.HasRoleAsync(OrgRole.Admin)) return;` at the start of a handler that only admins may use.

## Interactive pages

The sample pages use server-rendered forms. For pages with live updates (dashboards, drag and drop, typing-as-you-search),
add `@rendermode InteractiveServer` at the top. Interactive components should still create a fresh DbContext per
operation with `Tenant.CreateDbContextAsync()`, as above.
