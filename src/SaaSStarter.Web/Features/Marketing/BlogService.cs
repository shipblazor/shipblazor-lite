using Markdig;

namespace SaaSStarter.Web.Features.Marketing;

public sealed record BlogPost(
    string Slug,
    string Title,
    string Description,
    DateOnly Date,
    string? Author,
    IReadOnlyList<string> Tags,
    string Html,
    int ReadingMinutes);

/// <summary>
/// Blog posts are Markdown files in Content/blog. The file name (minus .md) is the URL slug.
/// Each file starts with front matter:
/// <code>
/// ---
/// title: My post
/// description: One-sentence summary for search results and social cards
/// date: 2026-11-18
/// author: Jane Doe
/// tags: launch, product
/// draft: false
/// ---
/// </code>
/// </summary>
public sealed class BlogService
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    private readonly IWebHostEnvironment environment;
    private readonly ILogger<BlogService> logger;
    private IReadOnlyList<BlogPost>? cache;

    public BlogService(IWebHostEnvironment environment, ILogger<BlogService> logger)
    {
        this.environment = environment;
        this.logger = logger;
    }

    /// <summary>Published posts, newest first. Reloaded on every call in Development so edits show immediately.</summary>
    public IReadOnlyList<BlogPost> GetPosts()
    {
        if (cache is not null && !environment.IsDevelopment())
        {
            return cache;
        }

        var folder = Path.Combine(environment.ContentRootPath, "Content", "blog");
        var posts = new List<BlogPost>();
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.md"))
            {
                try
                {
                    var post = Parse(Path.GetFileNameWithoutExtension(file).ToLowerInvariant(), File.ReadAllText(file));
                    if (post is not null)
                    {
                        posts.Add(post);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Skipping blog post {File}", file);
                }
            }
        }

        cache = posts.OrderByDescending(p => p.Date).ThenBy(p => p.Title).ToList();
        return cache;
    }

    public BlogPost? GetPost(string slug) =>
        GetPosts().FirstOrDefault(p => p.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));

    private static BlogPost? Parse(string slug, string text)
    {
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var body = text;

        text = text.Replace("\r\n", "\n");
        if (text.StartsWith("---\n"))
        {
            var end = text.IndexOf("\n---", 4, StringComparison.Ordinal);
            if (end > 0)
            {
                foreach (var line in text[4..end].Split('\n'))
                {
                    var colon = line.IndexOf(':');
                    if (colon > 0)
                    {
                        meta[line[..colon].Trim()] = line[(colon + 1)..].Trim().Trim('"');
                    }
                }
                body = text[(end + 4)..].TrimStart('-', '\n');
            }
        }

        if (meta.TryGetValue("draft", out var draft) && draft.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var title = meta.GetValueOrDefault("title") ?? slug;
        var date = DateOnly.TryParse(meta.GetValueOrDefault("date"), out var d) ? d : DateOnly.MinValue;
        var tags = (meta.GetValueOrDefault("tags") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var words = body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

        return new BlogPost(
            slug,
            title,
            meta.GetValueOrDefault("description") ?? "",
            date,
            meta.GetValueOrDefault("author"),
            tags,
            Markdown.ToHtml(body, Pipeline),
            Math.Max(1, (int)Math.Round(words / 220.0)));
    }
}
