using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.WinForms;

namespace Destructor.Windows;

internal sealed class PanelWindow : Form
{
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(24, 30, 30) };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 60 };
    private readonly EdgeTrigger edge = new();
    private readonly NotifyIcon tray;
    private readonly Device device;
    private readonly LocalPage page;
    private bool hover;
    private bool exiting;

    public PanelWindow(Device device, StartupRegistration startup)
    {
        this.device = device;
        Text = "Destructor";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = browser.DefaultBackgroundColor;
        ShowInTaskbar = false;
        TopMost = true;
        Controls.Add(browser);
        page = new LocalPage(browser, device, Conceal);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть задачи", null, (_, _) => Reveal());
        menu.Items.Add("Учётная запись", null, (_, _) =>
        {
            Reveal();
            page.Notify("account");
        });
        var launch = new StartupMenuItem(startup);
        menu.Opening += (_, _) => launch.ReadState();
        menu.Items.Add(launch);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выйти из приложения", null, (_, _) => { exiting = true; Close(); });
        tray = new NotifyIcon
        {
            Text = Text,
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) Reveal(); };
        timer.Tick += CheckEdge;
        FormClosing += (_, e) =>
        {
            if (exiting || e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true;
            Conceal();
        };
    }

    protected override bool ShowWithoutActivation => hover;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            var round = 2;
            DwmSetWindowAttribute(Handle, 33, in round, sizeof(int));
        }
    }

    public async Task InitializeAsync(string? initial)
    {
        PositionAt(Cursor.Position);
        if (initial != "--tray") Reveal();
        await page.StartAsync();
        await page.Ready.WaitAsync(TimeSpan.FromSeconds(25));
        if (initial != null && initial != "--tray")
            await ReceiveAsync(initial);
        if (!Visible) page.Notify("active", false);
        timer.Start();
    }

    public async Task ReceiveAsync(string activation)
    {
        Reveal();
        if (activation == "") return;
        await page.Ready;
        var state = await device.AuthorizeAsync(activation);
        if (!IsDisposed) page.Notify("signedIn", state);
    }

    private void CheckEdge(object? sender, EventArgs e)
    {
        var cursor = Cursor.Position;
        var now = Environment.TickCount64;
        if (Visible)
        {
            if (edge.ShouldHide(Bounds.Contains(cursor), device.Pinned || device.Hold ||
                Control.MouseButtons != MouseButtons.None || tray.ContextMenuStrip!.Visible, now))
                Conceal();
            return;
        }

        var work = Screen.FromPoint(cursor).WorkingArea;
        if (edge.ShouldShow(Control.MouseButtons == MouseButtons.None &&
            EdgeTrigger.Contains(work, cursor, ScaleAt(cursor)), now))
            Reveal(true);
    }

    private void Reveal(bool byHover = false)
    {
        if (IsDisposed) return;
        hover = byHover;
        edge.Opened(byHover);
        if (!Visible)
        {
            PositionAt(Cursor.Position);
            Show();
            page.Notify("active", true);
        }
        if (!byHover) Activate();
    }

    private void Conceal()
    {
        if (!Visible) return;
        page.Notify("active", false);
        Hide();
    }

    private void PositionAt(Point point)
    {
        var work = Screen.FromPoint(point).WorkingArea;
        var scale = ScaleAt(point);
        int Px(int units) => (int)Math.Round(units * scale);
        var gap = Px(12);
        var width = Math.Min(Px(414), work.Width - gap * 2);
        var height = Math.Min(Px(684), work.Height - gap * 2);
        Bounds = new Rectangle(work.Right - gap - width, work.Top + (work.Height - height) / 2, width, height);
    }

    private static double ScaleAt(Point cursor)
    {
        var monitor = MonitorFromPoint(cursor, 2);
        return GetDpiForMonitor(monitor, 0, out var dpi, out _) == 0 ? dpi / 96d : 1;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Icon?.Dispose();
            tray.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(Point pt, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, in int value, int size);
}
