namespace Destructor.Windows;

// The hot zone is deliberately shorter than the edge so the taskbar and window controls remain usable.
internal sealed class EdgeTrigger
{
    private long? entered;
    private long? left;
    private bool armed = true;
    private bool visited;

    private const int DwellMs = 260;
    public bool Waiting => entered.HasValue;
    public double Progress(long now) => entered is long start ? Math.Clamp((now - start) / (double)DwellMs, 0, 1) : 0;

    public static Rectangle Zone(Rectangle work, double scale)
    {
        var height = Math.Min(work.Height / 2, (int)Math.Round(300 * scale));
        var width = (int)Math.Ceiling(4 * scale);
        return new(work.Right - width, work.Top + (work.Height - height) / 2, width, height);
    }

    public static bool Contains(Rectangle work, Point cursor, double scale) => Zone(work, scale).Contains(cursor);

    public bool ShouldShow(bool inside, long now)
    {
        if (!inside)
        {
            entered = null;
            armed = true;
        }
        if (!inside || !armed)
            return false;
        entered ??= now;
        return now - entered >= DwellMs;
    }

    public void Opened(bool byHover)
    {
        entered = left = null;
        visited = byHover;
        armed = false;
    }

    public bool ShouldHide(bool inside, bool keepOpen, long now)
    {
        if (inside) visited = true;
        if (inside || keepOpen || !visited)
        {
            left = null;
            return false;
        }
        left ??= now;
        return now - left >= 650;
    }
}
