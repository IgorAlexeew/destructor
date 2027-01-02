using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Destructor.Windows;

internal sealed class PanelBackdrop : IAsyncDisposable
{
    private const int UseHostBackdropBrush = 17;
    private const string Personalize = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private readonly GlassLayer glass = new();
    private IntPtr activeWindow;

    internal PanelAppearance Current { get; private set; } = PanelAppearance.Default;

    private static bool Supported()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || SystemInformation.HighContrast)
            return false;
        try { return Registry.GetValue(Personalize, "EnableTransparency", null) is not 0; }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    // Don't recreate the compositor or reconfigure DWM on every slider movement.
    internal bool Apply(IntPtr window, PanelAppearance appearance, bool reset = false)
    {
        Current = appearance;
        if (reset || window != activeWindow || !appearance.Transparent) Disable();
        try
        {
            if (activeWindow == IntPtr.Zero)
            {
                if (!Supported()) return false;
                if (!appearance.Transparent) return true;
                activeWindow = window;
                Marshal.ThrowExceptionForHR(Attribute(window, 1));
                Marshal.ThrowExceptionForHR(DwmExtendFrameIntoClientArea(window, new Margins(-1)));
                glass.Attach(window);
            }
            glass.Update(appearance, GetDpiForWindow(window));
            return true;
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or NotSupportedException or InvalidCastException)
        {
            Disable();
            return false;
        }
    }

    private void Disable()
    {
        if (activeWindow == IntPtr.Zero) return;
        glass.Detach();
        Attribute(activeWindow, 0);
        DwmExtendFrameIntoClientArea(activeWindow, default);
        activeWindow = IntPtr.Zero;
    }

    public ValueTask DisposeAsync()
    {
        Disable();
        return glass.DisposeAsync();
    }

    private static int Attribute(IntPtr window, int value) =>
        DwmSetWindowAttribute(window, UseHostBackdropBrush, in value, sizeof(int));

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct Margins(int size)
    {
        public readonly int Left = size, Right = size, Top = size, Bottom = size;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr window, in Margins margins);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, in int value, int size);
}
