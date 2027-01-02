using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Destructor.Windows;

// DWM supplies a blurred desktop behind the transparent WebView. Keep the window
// fade independent: only the page background uses the user's transparency level.
internal sealed class PanelBackdrop
{
    private const int ImmersiveDarkMode = 20, SystemBackdropType = 38;
    private const int None = 1, TransientWindow = 3;
    private const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private bool active;

    internal PanelAppearance Current { get; private set; } = PanelAppearance.Default;

    private static bool Supported()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) || SystemInformation.HighContrast)
            return false;
        try { return Registry.GetValue(Personalize, "EnableTransparency", null) is not 0; }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    // Tell the UI when the system has disabled the effect. Do not lose the saved preference.
    internal bool Apply(IntPtr window, PanelAppearance appearance)
    {
        Current = appearance;
        bool available = Supported();
        if (available && appearance.Transparent)
        {
            active = true;
            int dark = appearance.Theme == "frost" ? 0 : 1;
            Attribute(window, ImmersiveDarkMode, dark);
            if (DwmExtendFrameIntoClientArea(window, new Margins(-1)) == 0 &&
                Attribute(window, SystemBackdropType, TransientWindow) == 0)
                return true;

            available = false;
        }
        if (active)
        {
            Attribute(window, SystemBackdropType, None);
            DwmExtendFrameIntoClientArea(window, default);
            active = false;
        }
        return available;
    }

    private static int Attribute(IntPtr window, int key, int value) =>
        DwmSetWindowAttribute(window, key, in value, sizeof(int));

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Margins(int size)
    {
        public readonly int Left = size, Right = size, Top = size, Bottom = size;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr window, in Margins margins);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, in int value, int size);
}
