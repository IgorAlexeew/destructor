using System.Runtime.InteropServices;

namespace Destructor.Windows;

internal sealed class PanelMotion
{
    private double started, from, duration;
    public double Progress { get; private set; }
    public double Opacity => Progress * Progress * (3 - 2 * Progress);
    public bool Opening { get; private set; }
    public bool Moving => duration > 0;
    private double Target => Opening ? 1 : 0;

    public void Begin(bool open, double now, bool animate)
    {
        Advance(now);
        Opening = open;
        from = Progress;
        started = now;
        duration = animate ? (open ? 160 : 128) * Math.Abs(Target - from) : 0;
        if (!Moving) Progress = Target;
    }

    public void Advance(double now)
    {
        if (!Moving) return;
        var t = Math.Clamp((now - started) / duration, 0, 1);
        // Move promptly from the edge and brake into the resting position.
        // Opacity follows a softer curve so the first frame is barely visible.
        var eased = Opening ? t * (2 - t) : t * t * (3 - 2 * t);
        Progress = from + (Target - from) * eased;
        if (t == 1)
        {
            Progress = Target;
            duration = 0;
        }
    }

    public static bool AnimationsEnabled =>
        SystemParametersInfo(0x1042 /* SPI_GETCLIENTAREAANIMATION */, 0, out var enabled, 0) && enabled != 0;

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint param, out int result, uint flags);
}

internal readonly record struct PanelPlacement(Rectangle Bounds, int Gap, int Travel)
{
    public static PanelPlacement On(Screen screen)
    {
        var work = screen.WorkingArea;
        // Don't slide onto a right-hand neighbour or over a vertical taskbar.
        var blocked = work.Right != screen.Bounds.Right ||
            Screen.AllScreens.Any(other => other.Bounds.Left == work.Right &&
                other.Bounds.Bottom > work.Top && other.Bounds.Top < work.Bottom);
        return At(work, ScaleAt(work.Location), blocked);
    }

    public static PanelPlacement At(Rectangle work, double scale, bool blocked = false)
    {
        int Px(int units) => (int)Math.Round(units * scale);
        var gap = Math.Min(Px(12), Math.Min(work.Width, work.Height) / 4);
        var width = Math.Min(Px(414), work.Width - gap * 2);
        var height = Math.Min(Px(684), work.Height - gap * 2);
        var travel = blocked ? gap : Math.Min(Px(30), width / 8);
        return new(new(work.Right - gap - width, work.Top + (work.Height - height) / 2, width, height), gap, travel);
    }

    public int LeftAt(double progress) => Bounds.Left + (int)Math.Round(Travel * (1 - progress));

    // Include the path between the marker and the panel so resting at the edge keeps it open.
    public bool Contains(Point cursor) => Rectangle.FromLTRB(Bounds.Left, Bounds.Top,
        Bounds.Right + Gap, Bounds.Bottom).Contains(cursor);

    public static double ScaleAt(Point cursor)
    {
        var monitor = MonitorFromPoint(cursor, 2);
        return GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96d : 1;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point pt, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
}
