using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Options;

namespace SaaSStarter.Web.Features.Marketing;

public static class SeoEndpoints
{
    /// <summary>Public pages listed in the sitemap. Add your own marketing pages here.</summary>
    private static readonly string[] StaticPages = ["/", "/blog", "/terms", "/privacy"];

    public static IEndpointRouteBuilder MapSeoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/sitemap.xml", (HttpRequest request, IOptions<SiteOptions> site, BlogService blog) =>
        {
            var baseUrl = BaseUrl(request, site.Value);
            XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

            var urls = StaticPages.Select(path => new XElement(ns + "url", new XElement(ns + "loc", baseUrl + path)))
                .Concat(blog.GetPosts().Select(post => new XElement(ns + "url",
                    new XElement(ns + "loc", $"{baseUrl}/blog/{post.Slug}"),
                    new XElement(ns + "lastmod", post.Date.ToString("yyyy-MM-dd")))));

            var xml = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement(ns + "urlset", urls));
            return Results.Text(xml.Declaration + "\n" + xml.Root, "application/xml", Encoding.UTF8);
        }).AllowAnonymous();

        app.MapGet("/robots.txt", (HttpRequest request, IOptions<SiteOptions> site) =>
        {
            var text = $"""
                User-agent: *
                Allow: /
                Disallow: /app
                Disallow: /admin
                Disallow: /Account
                Disallow: /invite
                Disallow: /dev

                Sitemap: {BaseUrl(request, site.Value)}/sitemap.xml
                """;
            return Results.Text(text, "text/plain", Encoding.UTF8);
        }).AllowAnonymous();

        return app;
    }

    public static string BaseUrl(HttpRequest request, SiteOptions site) =>
        string.IsNullOrWhiteSpace(site.BaseUrl)
            ? $"{request.Scheme}://{request.Host}{request.PathBase}"
            : site.BaseUrl.TrimEnd('/');
}
