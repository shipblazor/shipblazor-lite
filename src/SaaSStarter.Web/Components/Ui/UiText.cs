using Microsoft.Extensions.Localization;

namespace SaaSStarter.Web.Components.Ui;

/// <summary>Small text helpers shared by UI components.</summary>
public static class UiText
{
    /// <summary>"Acme Inc" → "AI", "maria" → "MA", "jean-luc.picard" → "JP".</summary>
    public static string Initials(string text)
    {
        var parts = text.Split([' ', '.', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        var letters = parts.Length >= 2
            ? $"{parts[0][0]}{parts[1][0]}"
            : text.Length >= 2 ? text[..2] : text;
        return letters.ToUpperInvariant();
    }

    /// <summary>A stable hue (0–359) for a string, used to color avatars.</summary>
    public static int Hue(string text)
    {
        var hash = 17;
        foreach (var c in text.ToLowerInvariant())
        {
            hash = unchecked(hash * 31 + c);
        }
        return Math.Abs(hash % 12) * 30;
    }

    /// <summary>"today", "yesterday", "3 days ago", or a short date, in the current language.</summary>
    public static string Ago(DateTime utc, IStringLocalizer l)
    {
        var days = (DateTime.UtcNow.Date - utc.Date).Days;
        return days switch
        {
            <= 0 => l["today"],
            1 => l["yesterday"],
            < 7 => l["{0} days ago", days],
            _ => utc.ToString("d MMM yyyy"),
        };
    }

    /// <summary>A file size people can read: "820 B", "20.5 KB", "3.4 MB", "10 GB".</summary>
    public static string FileSize(long bytes) => bytes switch
    {
        >= 1073741824 => $"{bytes / 1073741824.0:0.#} GB",
        >= 1048576 => $"{bytes / 1048576.0:0.#} MB",
        >= 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes} B",
    };
}
