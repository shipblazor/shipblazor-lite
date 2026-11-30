using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Components;
using SaaSStarter.Web.Components.Account;
using SaaSStarter.Web.Data;
using SaaSStarter.Web.Features.Audit;
using SaaSStarter.Web.Features.Jobs;
using SaaSStarter.Web.Features.Notifications;
using SaaSStarter.Web.Features.Email;
using SaaSStarter.Web.Features.Localization;
using SaaSStarter.Web.Features.Marketing;
using SaaSStarter.Web.Features.Tenancy;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

var authentication = builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    });
authentication.AddIdentityCookies();

// Database: Sqlite (default), Postgres or SqlServer via Database:Provider.
builder.Services.AddAppDatabase(builder.Configuration);

// Keep encryption keys in the database so sign-ins survive restarts and scale-out.
builder.Services.AddDataProtection()
    .PersistKeysToDbContext<ApplicationDbContext>()
    .SetApplicationName("SaaSStarter");

// Behind Azure Container Apps / a reverse proxy, trust X-Forwarded-Proto/For so URLs use https.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = true;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddAppEmail(builder.Configuration, builder.Environment);

// Multi-tenancy
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<TenantContext>();
builder.Services.AddScoped<InvitationService>();
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<NotificationService>();

// Background maintenance (expired invitations, old notifications)
builder.Services.AddHostedService<MaintenanceWorker>();

// Languages and right-to-left support (Localization:Cultures) and theme preference
builder.Services.AddAppLocalization(builder.Configuration);
// Write non-Latin text (Arabic, accents...) as-is instead of &#x...; codes: smaller, readable HTML.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
    options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

// Liveness endpoint for containers and uptime monitors
builder.Services.AddHealthChecks();

// Marketing site and blog
builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.Section));
builder.Services.AddSingleton<BlogService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseForwardedHeaders();
app.UseRequestLocalization();

// Apply migrations on startup in development, and in production when Database:MigrateOnStartup is true.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();
app.MapTenancyEndpoints();
app.MapAccountEndpoints();
app.MapSeoEndpoints();
app.MapHealthChecks("/health");
app.MapCultureEndpoints();

app.Run();

// Lets the integration tests in tests/SaaSStarter.Tests start the app in memory.
public partial class Program;
