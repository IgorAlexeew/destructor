using System.Text.Json;

namespace Destructor.Windows;

// This is a per-device preference, independent of the current account and its snapshot.
internal sealed record PanelAppearance(string Theme, bool Transparent, int Transparency, string Accent = "orange",
    string? Mode = null, int Blur = 30, bool GrayEdge = false)
{
    // Before mode was independent, Frost was the only light theme.
    public string Mode { get; init; } = Mode ?? (Theme == "frost" ? "light" : "dark");

    internal static readonly PanelAppearance Default = new("night", false, 50);

    internal Color EdgeColor => GrayEdge ? Color.FromArgb(171, 171, 171) : PanelPalette.Accents[Accent];

    private bool Valid => PanelPalette.Themes.Contains(Theme) && Mode is "dark" or "light" &&
        Accent != null && PanelPalette.Accents.ContainsKey(Accent) &&
        Transparency is >= 1 and <= 80 && Blur is >= 0 and <= 100;

    internal static PanelAppearance Load(DeviceStorage storage) =>
        storage.Read<PanelAppearance>() is { Valid: true } saved ? saved : Default;

    internal static PanelAppearance Parse(JsonElement input)
    {
        var appearance = new PanelAppearance(input.GetProperty("theme").GetString() ?? "",
            input.GetProperty("transparent").GetBoolean(), input.GetProperty("transparency").GetInt32(),
            input.TryGetProperty("accent", out var accent) ? accent.GetString() ?? "" : "orange",
            input.TryGetProperty("mode", out var mode) ? mode.GetString() ?? "" : null,
            input.TryGetProperty("blur", out var blur) ? blur.GetInt32() : Default.Blur,
            input.TryGetProperty("grayEdge", out var edge) && edge.GetBoolean());
        return appearance.Valid ? appearance : throw new InvalidDataException();
    }
}
