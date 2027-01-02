using System.Text.Json;

namespace Destructor.Windows;

// Read the same JSON object as the WebView and the Android resource generator.
internal static class PanelPalette
{
    internal static readonly IReadOnlySet<string> Themes;
    internal static readonly IReadOnlyDictionary<string, Color> Accents;

    static PanelPalette()
    {
        using var source = typeof(PanelPalette).Assembly.GetManifestResourceStream("ui.palettes.js")
            ?? throw new InvalidDataException("Missing colour catalogue.");
        using var reader = new StreamReader(source);
        var text = reader.ReadToEnd();
        using var json = JsonDocument.Parse(text[text.IndexOf('{')..(text.LastIndexOf('}') + 1)]);
        Themes = json.RootElement.GetProperty("themes").EnumerateObject().Select(p => p.Name).ToHashSet();
        Accents = json.RootElement.GetProperty("accents").EnumerateObject()
            .ToDictionary(p => p.Name, p => ColorTranslator.FromHtml(p.Value.GetProperty("bright").GetString() ?? throw new InvalidDataException()));
    }
}
