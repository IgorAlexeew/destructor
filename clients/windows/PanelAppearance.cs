using System.Text.Json;

namespace Destructor.Windows;

// This is a per-device preference, independent of the current account and its snapshot.
internal sealed record PanelAppearance(string Theme, bool Transparent, int Transparency)
{
    internal static readonly PanelAppearance Default = new("night", false, 30);

    private bool Valid => Theme is "night" or "pine" or "frost" && Transparency is >= 1 and <= 34;

    internal static PanelAppearance Load(DeviceStorage storage) =>
        storage.Read<PanelAppearance>() is { Valid: true } saved ? saved : Default;

    internal static PanelAppearance Parse(JsonElement input)
    {
        var appearance = new PanelAppearance(input.GetProperty("theme").GetString() ?? "",
            input.GetProperty("transparent").GetBoolean(), input.GetProperty("transparency").GetInt32());
        return appearance.Valid ? appearance : throw new InvalidDataException();
    }
}
