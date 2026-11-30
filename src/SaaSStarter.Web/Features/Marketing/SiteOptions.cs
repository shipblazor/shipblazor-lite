namespace SaaSStarter.Web.Features.Marketing;

/// <summary>Brand and SEO settings (section "Site" in appsettings.json).</summary>
public sealed class SiteOptions
{
    public const string Section = "Site";

    public string Name { get; set; } = "SaaSStarter";
    public string Tagline { get; set; } = "Ship your SaaS this month.";
    public string Description { get; set; } = "A production-ready SaaS app.";

    /// <summary>Public URL, e.g. https://www.example.com. Used for canonical links and the sitemap. Falls back to the request URL.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>Absolute or root-relative URL of the default social sharing image (1200x630).</summary>
    public string SocialImage { get; set; } = "/og-image.png";

    public string? TwitterHandle { get; set; }
    public string SupportEmail { get; set; } = "support@example.com";
    public string CompanyName { get; set; } = "Your Company";
}
