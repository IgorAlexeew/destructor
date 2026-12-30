namespace Destructor.Windows;

// The hot zone is deliberately shorter than the edge so the taskbar and window controls remain usable.
internal sealed class EdgeTrigger
{
    private long? entered;
    private long? left;
    private bool armed = true;
    private bool visited;

    public static bool Contains(Rectangle work, Point cursor, double scale)
    {
        var radius = Math.Min(work.Height / 4, (int)Math.Round(150 * scale));
        return work.Contains(cursor) && cursor.X >= work.Right - Math.Ceiling(3 * scale)
            && Math.Abs(cursor.Y - (work.Top + work.Height / 2)) <= radius;
    }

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
        return now - entered >= 260;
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
