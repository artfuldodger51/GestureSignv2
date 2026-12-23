using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace GestureSign.Foundation.Localization;

/// <summary>Shared UI and daemon text. Catalog keys are stable English format strings.</summary>
public static class SharedLocalization
{
    private static readonly ConcurrentDictionary<string, Dictionary<string, string>> Catalogs = new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<string, string> Catalog(string culture) => Catalogs.GetOrAdd(culture, name =>
    {
        using var stream = typeof(SharedLocalization).Assembly.GetManifestResourceStream("Shared." + name + ".json");
        return stream is null ? new(StringComparer.Ordinal) : JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new(StringComparer.Ordinal);
    });
    public static string Format(string culture, string english, params object[] args)
    {
        if (string.IsNullOrWhiteSpace(culture)) culture = CultureInfo.CurrentUICulture.Name;
        string template = Catalog(culture).TryGetValue(english, out var value) ? value : english;
        if (args.Length == 0) return template;
        try { return string.Format(CultureInfo.GetCultureInfo(culture), template, args); }
        catch (CultureNotFoundException) { return string.Format(CultureInfo.InvariantCulture, template, args); }
    }
}
