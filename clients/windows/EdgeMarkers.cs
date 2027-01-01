using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;

namespace Destructor.Windows;

// This window is a visual hint only. The pointer and clicks still reach the window below it.
internal sealed class EdgeMarker : Form
{
    private double progress;

    public EdgeMarker()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Opacity = .84;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            const int noActivate = 0x08000000, toolWindow = 0x80, layered = 0x80000, transparent = 0x20;
            var parameters = base.CreateParams;
            parameters.Style |= unchecked((int)0x80000000); // WS_POPUP keeps the rail narrower than a window frame.
            parameters.ExStyle |= noActivate | toolWindow | layered | transparent;
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x84 /* WM_NCHITTEST */)
        {
            message.Result = -1; // HTTRANSPARENT
            return;
        }
        base.WndProc(ref message);
    }

    public void Highlight(double amount)
    {
        if (amount == progress) return;
        progress = amount;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.FromArgb(29, 41, 39));
        var end = Color.FromArgb(77, 89, 84);
        var warm = Color.FromArgb(255, 143, 82);
        var middle = progress > 0 ? Color.FromArgb(255, 198, 129) : warm;
        var reach = (float)(.09 + .40 * progress);
        using var brush = new LinearGradientBrush(ClientRectangle, end, end, 90f)
        {
            InterpolationColors = new ColorBlend
            {
                Colors = [end, warm, middle, warm, end],
                Positions = [0, .5f - reach, .5f, .5f + reach, 1]
            }
        };
        g.FillRectangle(brush, 1, 1, Width - 1, Height - 2);
    }
}

internal sealed class EdgeMarkers : IDisposable
{
    private readonly Dictionary<string, EdgeMarker> markers = [];
    private long nextRefresh;
    private IntPtr foreground;

    public void Refresh(long now)
    {
        var window = GetForegroundWindow();
        if (now < nextRefresh && foreground == window) return;
        nextRefresh = now + 1000;
        foreground = window;
        var screens = Screen.AllScreens;
        var covered = CoveringWindow(window);
        foreach (var removed in markers.Keys.Except(screens.Select(s => s.DeviceName)).ToArray())
        {
            markers[removed].Dispose();
            markers.Remove(removed);
        }
        foreach (var screen in screens)
        {
            if (!markers.TryGetValue(screen.DeviceName, out var marker))
                markers[screen.DeviceName] = marker = new EdgeMarker();
            if (covered.Contains(screen.Bounds))
            {
                marker.Hide();
                continue;
            }

            var work = screen.WorkingArea;
            var zone = EdgeTrigger.Zone(work, PanelPlacement.ScaleAt(work.Location));
            if (marker.Bounds != zone) marker.Bounds = zone;
            if (!marker.Visible) marker.Show();
        }
    }

    public bool Contains(string monitor, Point cursor) =>
        markers.TryGetValue(monitor, out var marker) && marker.Visible && marker.Bounds.Contains(cursor);

    public void Highlight(string monitor, double progress)
    {
        foreach (var pair in markers)
            pair.Value.Highlight(pair.Key == monitor ? progress : 0);
    }

    public void Hide()
    {
        foreach (var marker in markers.Values)
        {
            marker.Hide();
            marker.Highlight(0);
        }
        nextRefresh = 0;
    }

    private static Rectangle CoveringWindow(IntPtr window)
    {
        if (window == IntPtr.Zero || !GetWindowRect(window, out var rect)) return Rectangle.Empty;
        var name = new StringBuilder(128);
        GetClassName(window, name, name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return Rectangle.Empty;
        return Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
    }

    public void Dispose()
    {
        foreach (var marker in markers.Values) marker.Dispose();
        markers.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
}
