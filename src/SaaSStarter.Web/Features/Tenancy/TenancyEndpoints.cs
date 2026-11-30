using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace SaaSStarter.Web.Features.Tenancy;

public static class TenancyEndpoints
{
    public static IEndpointRouteBuilder MapTenancyEndpoints(this IEndpointRouteBuilder app)
    {
        // Posted by the organization switcher in the nav menu. Antiforgery is validated
        // automatically because the endpoint binds [FromForm] and UseAntiforgery() is on.
        app.MapPost("/app/switch-org", async (
            ClaimsPrincipal user,
            [FromForm] Guid organizationId,
            [FromServices] OrganizationService organizations) =>
        {
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
            {
                return Results.Unauthorized();
            }

            await organizations.SwitchAsync(userId, organizationId);
            return Results.LocalRedirect("~/app");
        }).RequireAuthorization();

        return app;
    }
}
