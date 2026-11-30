using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;

namespace SaaSStarter.Web.Features.Localization;

public static class LocalizationSetup
{
    public const string ThemeCookie = "theme";

    /// <summary>Languages from Localization:Cultures (first = default) and the JSON translation files.</summary>
    public static IServiceCollection AddAppLocalization(this IServiceCollection services, IConfiguration configuration)
    {
        var cultures = configuration.GetSection("Localization:Cultures").Get<string[]>() is { Length: > 0 } configured
            ? configured
            : ["en"];

        services.AddLocalization();
        services.AddSingleton<IStringLocalizerFactory, JsonStringLocalizerFactory>();
        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.SetDefaultCulture(cultures[0])
                .AddSupportedCultures(cultures)
                .AddSupportedUICultures(cultures);
            options.ApplyCurrentCultureToResponseHeaders = true;
        });
        services.AddHttpContextAccessor();
        services.AddScoped<UserPreferences>();
        return services;
    }

    /// <summary>GET /culture/ar?returnUrl=/app switches language (remembered in a cookie for a year).</summary>
    public static IEndpointRouteBuilder MapCultureEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/culture/{culture}", (string culture, string? returnUrl, HttpContext context, IOptions<RequestLocalizationOptions> options) =>
        {
            var supported = options.Value.SupportedUICultures?.FirstOrDefault(c => c.Name.Equals(culture, StringComparison.OrdinalIgnoreCase));
            if (supported is null)
            {
                return Results.BadRequest();
            }

            context.Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(supported)),
                new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax, Path = "/" });

            return Results.LocalRedirect(SafeLocalPath(returnUrl));
        }).AllowAnonymous();

        return app;
    }

    private static string SafeLocalPath(string? returnUrl)
    {
        var path = "/" + (returnUrl ?? "").TrimStart('/', '\\');
        return path.Contains("//") || path.Contains('\\') ? "/" : path;
    }
}

/// <summary>The visitor's theme and language, for rendering the right choices as selected.</summary>
public sealed class UserPreferences(IHttpContextAccessor accessor, IOptions<RequestLocalizationOptions> options)
{
    /// <summary>"light", "dark" or "system" (follow the device).</summary>
    public string Theme => accessor.HttpContext?.Request.Cookies[LocalizationSetup.ThemeCookie] switch
    {
        "light" => "light",
        "dark" => "dark",
        _ => "system",
    };

    /// <summary>Whether the person collapsed the sidebar to icons (desktop only). Saved in a cookie by app.js.</summary>
    public bool SidebarCollapsed => accessor.HttpContext?.Request.Cookies["sidebar"] == "collapsed";

    public CultureInfo Culture => CultureInfo.CurrentUICulture;

    public bool IsRightToLeft => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;

    public IReadOnlyList<CultureInfo> Cultures => options.Value.SupportedUICultures?.ToList() ?? [CultureInfo.CurrentUICulture];

    /// <summary>A language's own name, e.g. "Français", "العربية".</summary>
    public static string DisplayName(CultureInfo culture)
    {
        var name = culture.NativeName;
        return name.Length > 0 ? char.ToUpper(name[0], culture) + name[1..] : culture.Name;
    }
}
