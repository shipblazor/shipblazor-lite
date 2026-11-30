using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Localization;

namespace SaaSStarter.Web.Features.Localization;

/// <summary>Marker type for the app's shared translations: inject <c>IStringLocalizer&lt;SharedText&gt;</c>.</summary>
public sealed class SharedText;

/// <summary>
/// Translations are plain JSON files in Content/i18n, one per language (ar.json, fr.json...), mapping the
/// English text to its translation: { "Projects": "المشاريع" }. Missing entries fall back to English, so
/// a page never breaks because a translation is missing. To add a language, copy a file and add the culture
/// to Localization:Cultures in appsettings.json.
/// </summary>
public sealed class JsonStringLocalizerFactory(IWebHostEnvironment environment, ILogger<JsonStringLocalizerFactory> logger)
    : IStringLocalizerFactory
{
    private readonly Lazy<JsonStringLocalizer> localizer = new(() => new JsonStringLocalizer(Load(environment, logger)));

    public IStringLocalizer Create(Type resourceSource) => localizer.Value;

    public IStringLocalizer Create(string baseName, string location) => localizer.Value;

    private static Dictionary<string, Dictionary<string, string>> Load(IWebHostEnvironment environment, ILogger logger)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var folder = Path.Combine(environment.ContentRootPath, "Content", "i18n");
        if (!Directory.Exists(folder))
        {
            return result;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            try
            {
                var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? [];
                result[Path.GetFileNameWithoutExtension(file)] = entries;
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Translation file {File} is not valid JSON and was skipped", file);
            }
        }
        return result;
    }
}

public sealed class JsonStringLocalizer(Dictionary<string, Dictionary<string, string>> translations) : IStringLocalizer
{
    public LocalizedString this[string name]
    {
        get
        {
            var value = Find(name);
            return new LocalizedString(name, value ?? name, resourceNotFound: value is null);
        }
    }

    public LocalizedString this[string name, params object[] arguments]
    {
        get
        {
            var value = Find(name);
            return new LocalizedString(name, string.Format(CultureInfo.CurrentCulture, value ?? name, arguments), resourceNotFound: value is null);
        }
    }

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        Current()?.Select(kv => new LocalizedString(kv.Key, kv.Value)) ?? [];

    private string? Find(string name) =>
        Current() is { } entries && entries.TryGetValue(name, out var value) && !string.IsNullOrEmpty(value) ? value : null;

    private Dictionary<string, string>? Current()
    {
        var culture = CultureInfo.CurrentUICulture;
        return translations.GetValueOrDefault(culture.Name) ?? translations.GetValueOrDefault(culture.TwoLetterISOLanguageName);
    }
}
