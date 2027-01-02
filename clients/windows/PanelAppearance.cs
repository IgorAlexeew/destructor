using System.Text.Json;

namespace Destructor.Windows;

// This is a per-device preference, independent of the current account and its snapshot.
internal sealed record PanelAppearance(string Theme, bool Transparent, int Transparency, string Accent = "orange",
    string? Mode = null)
{
    // Before mode was independent, Frost was the only light theme.
    public string Mode { get; init; } = Mode ?? (Theme == "frost" ? "light" : "dark");

    internal static readonly PanelAppearance Default = new("night", false, 30);

    private bool Valid => Theme is "night" or "pine" or "frost" or "coal" or "stone" or "ochre" or "sea" or "plum" or "clay" &&
        Mode is "dark" or "light" &&
        Accent is "orange" or "sand" or "sage" or "sky" or "lilac" or "rose" or "silver" &&
        Transparency is >= 1 and <= 34;

    internal static PanelAppearance Load(DeviceStorage storage) =>
        storage.Read<PanelAppearance>() is { Valid: true } saved ? saved : Default;

    internal static PanelAppearance Parse(JsonElement input)
    {
        var appearance = new PanelAppearance(input.GetProperty("theme").GetString() ?? "",
            input.GetProperty("transparent").GetBoolean(), input.GetProperty("transparency").GetInt32(),
            input.TryGetProperty("accent", out var accent) ? accent.GetString() ?? "" : "orange",
            input.TryGetProperty("mode", out var mode) ? mode.GetString() ?? "" : null);
        return appearance.Valid ? appearance : throw new InvalidDataException();
    }
}
