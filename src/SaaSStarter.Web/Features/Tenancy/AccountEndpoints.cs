using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SaaSStarter.Web.Data;
using SaaSStarter.Web.Features.Audit;
using SaaSStarter.Web.Features.Notifications;

namespace SaaSStarter.Web.Features.Tenancy;

/// <summary>Organization data export and small account actions posted from the app's pages.</summary>
public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        // Everything an organization has stored, as one JSON file (GDPR data portability).
        app.MapGet("/app/settings/export", async (
            ClaimsPrincipal user, OrganizationService organizations,
            IDbContextFactory<ApplicationDbContext> dbFactory, AuditLog audit) =>
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var membership = await organizations.GetCurrentAsync(userId);
            if (membership is not { Role: >= OrgRole.Admin })
            {
                return Results.Forbid();
            }

            await using var db = await dbFactory.CreateDbContextAsync();
            db.TenantId = membership.OrganizationId;
            var orgId = membership.OrganizationId;
            var org = await db.Organizations.AsNoTracking().FirstAsync(o => o.Id == orgId);
            var export = new
            {
                ExportedUtc = DateTime.UtcNow,
                Organization = new { org.Id, org.Name, org.Slug, org.CreatedUtc },
                Members = await db.OrganizationMembers.Where(m => m.OrganizationId == orgId)
                    .Select(m => new { m.User.Email, Role = m.Role.ToString(), m.JoinedUtc }).ToListAsync(),
                PendingInvitations = await db.Invitations.Where(i => i.OrganizationId == orgId && i.AcceptedUtc == null)
                    .Select(i => new { i.Email, Role = i.Role.ToString(), i.CreatedUtc, i.ExpiresUtc }).ToListAsync(),
                Projects = await db.Projects.Select(p => new { p.Id, p.Name, p.Notes, p.CreatedUtc }).ToListAsync(),
                Activity = await db.AuditEvents.Where(a => a.OrganizationId == orgId).OrderByDescending(a => a.CreatedUtc)
                    .Select(a => new { a.CreatedUtc, a.ActorEmail, a.Action, a.Target }).ToListAsync(),
            };
            await audit.RecordAsync(orgId, AuditActions.DataExported);

            var json = JsonSerializer.SerializeToUtf8Bytes(export, new JsonSerializerOptions { WriteIndented = true });
            return Results.File(json, "application/json", $"{org.Slug}-export-{DateTime.UtcNow:yyyyMMdd}.json");
        }).RequireAuthorization();

        app.MapPost("/app/notifications/read", async (ClaimsPrincipal user, [FromForm] string? returnUrl, NotificationService notifications) =>
        {
            await notifications.MarkAllReadAsync(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
            return Results.LocalRedirect("~/app/notifications");
        }).RequireAuthorization();

        app.MapPost("/app/onboarding/dismiss", async (ClaimsPrincipal user, [FromForm] string? confirm, IDbContextFactory<ApplicationDbContext> dbFactory) =>
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
            await using var db = await dbFactory.CreateDbContextAsync();
            await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(set => set.SetProperty(u => u.OnboardingDismissed, true));
            return Results.LocalRedirect("~/app");
        }).RequireAuthorization();

        return app;
    }
}
