using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.WinForms;

namespace Destructor.Windows;

internal sealed class PanelWindow : Form
{
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(24, 30, 30) };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 60 };
    private readonly EdgeTrigger edge = new();
    private readonly PanelMotion motion = new();
    private readonly EdgeMarkers? markers;
    private PanelPlacement placement;
    private string? monitor;
    private long nextPositionCheck;
    private bool automaticClose;
    private readonly NotifyIcon tray;
    private readonly Device device;
    private readonly LocalPage page;
    private readonly WindowsUpdates? updates;
    private bool hover;
    private bool exiting;

    public PanelWindow(Device device, StartupRegistration startup, EdgeMarkers? markers = null, string? profile = null)
    {
        this.device = device;
        this.markers = markers;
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
        if (profile != null)
        {
            updates = new WindowsUpdates(profile, page.Notify, ExitFromTray);
            page.InstallUpdate = updates.InstallAsync;
            menu.Items.Add("Проверить обновления", null, (_, _) =>
            {
                Reveal();
                updates.Check(true);
            });
        }
        var launch = new StartupMenuItem(startup);
        menu.Opening += (_, _) => launch.ReadState();
        menu.Items.Add(launch);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выйти из приложения", null, (_, _) => ExitFromTray());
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

    private void ExitFromTray()
    {
        exiting = true;
        Close();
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
        await page.StartAsync();
        await page.Ready.WaitAsync(TimeSpan.FromSeconds(25));
        if (initial != "--tray") await ReceiveAsync(initial ?? "");
        if (!Visible)
        {
            page.Notify("active", false);
            markers?.Refresh(Environment.TickCount64);
        }
        timer.Start();
        updates?.Check(false);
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
        var interacting = Control.MouseButtons != MouseButtons.None || tray.ContextMenuStrip!.Visible;
        if (!Visible)
        {
            if (markers == null) return;
            markers.Refresh(now);
            var screen = Screen.FromPoint(cursor).DeviceName;
            if (screen != monitor) edge.ShouldShow(false, now);
            monitor = screen;
            var hit = !interacting && markers.Contains(screen, cursor);
            if (edge.ShouldShow(hit, now)) Reveal(true);
            else markers.Highlight(screen, edge.Progress(now));
        }
        else
        {
            if (now >= nextPositionCheck && !motion.Moving)
            {
                nextPositionCheck = now + 1000;
                var screen = Screen.FromRectangle(placement.Bounds);
                var work = screen.WorkingArea;
                var layout = PanelPlacement.At(work, PanelPlacement.ScaleAt(work.Location));
                if (layout != placement || Bounds != layout.Bounds)
                {
                    placement = layout;
                    Bounds = placement.Bounds;
                }
            }
            var inside = placement.Contains(cursor);
            var hold = interacting || device.Pinned || device.Hold || updates?.Installing == true;
            if (motion.Opening && edge.ShouldHide(inside, hold, now))
                Conceal(automatic: true);
            else if (!motion.Opening && automaticClose && (inside || hold))
                Reveal(true);
            if (motion.Moving) RenderMotion(now);
        }
        timer.Interval = motion.Moving || edge.Waiting ? 16 : 60;
    }

    private void Reveal(bool byHover = false)
    {
        if (IsDisposed) return;
        hover = byHover;
        automaticClose = false;
        edge.Opened(byHover);
        if (!Visible || !motion.Opening)
        {
            markers?.Hide();
            var now = Environment.TickCount64;
            motion.Begin(true, now, PanelMotion.AnimationsEnabled);
            if (!Visible) PositionAt(Cursor.Position);
            RenderMotion(now);
            if (!Visible)
            {
                Show();
                page.Notify("active", true);
            }
            timer.Interval = 16;
        }
        if (!byHover) Activate();
    }

    private void Conceal() => Conceal(automatic: false);

    private void Conceal(bool automatic)
    {
        if (!Visible) return;
        automaticClose = automatic;
        var now = Environment.TickCount64;
        motion.Begin(false, now, PanelMotion.AnimationsEnabled);
        timer.Interval = 16;
        RenderMotion(now);
    }

    private void RenderMotion(long now)
    {
        motion.Advance(now);
        if (!motion.Opening && !motion.Moving)
        {
            Hide();
            page.Notify("active", false);
            markers?.Refresh(now);
            return;
        }
        // Move only within the outer margin, without resizing or reflowing WebView2.
        Left = placement.LeftAt(motion.Progress);
        Opacity = Math.Max(.01, motion.Progress);
    }

    private void PositionAt(Point point)
    {
        placement = PanelPlacement.At(Screen.FromPoint(point).WorkingArea, PanelPlacement.ScaleAt(point));
        Bounds = placement.Bounds;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            markers?.Dispose();
            updates?.Dispose();
            tray.Visible = false;
            tray.ContextMenuStrip?.Dispose();
            tray.Icon?.Dispose();
            tray.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, in int value, int size);
}
