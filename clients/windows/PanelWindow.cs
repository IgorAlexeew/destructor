using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.WinForms;

namespace Destructor.Windows;

internal sealed class PanelWindow : Form
{
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent };
    private readonly PanelBackdrop backdrop = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly EdgeTrigger edge = new();
    private readonly PanelMotion motion = new();
    private readonly EdgeMarkers? markers;
    private PanelPlacement placement;
    private string? monitor;
    private long nextPositionCheck;
    private bool automaticClose;
    private bool animating;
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
        BackColor = Color.Black;
        ShowInTaskbar = false;
        Controls.Add(browser);
        page = new LocalPage(browser, device, Conceal, PreviewAppearance);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Открыть задачи", null, (_, _) => Reveal());
        menu.Items.Add("Оформление панели", null, (_, _) =>
        {
            Reveal();
            page.Notify("appearance");
        });
        menu.Items.Add("Учётная запись", null, (_, _) =>
        {
            Reveal();
            page.Notify("account");
        });
        if (profile != null)
        {
            updates = new WindowsUpdates(profile, NotifyUpdate, ExitFromTray);
            page.InstallUpdate = updates.InstallAsync;
            menu.Items.Add("Проверить обновления", null, (_, _) =>
            {
                Reveal();
                _ = updates.CheckAsync(true);
            });
        }
        var launch = new StartupMenuItem(startup);
        menu.Opening += (_, e) =>
        {
            if (updates?.Installing == true) e.Cancel = true;
            else launch.ReadState();
        };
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

    private void NotifyUpdate(string name, string? value)
    {
        if (name == "update") tray.Text = value == null ? Text : $"{Text} · доступно обновление {value}";
        page.Notify(name, value);
    }

    private void ExitFromTray()
    {
        exiting = true;
        Close();
    }

    protected override bool ShowWithoutActivation => hover;

    internal ValueTask ShutdownGlassAsync() => backdrop.DisposeAsync();

    private bool PreviewAppearance(PanelAppearance appearance)
    {
        markers?.SetColor(appearance.EdgeColor);
        return backdrop.Apply(Handle, appearance);
    }

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        // WM_POWERBROADCAST / PBT_APMRESUMEAUTOMATIC
        if (message.Msg == 0x0218 && message.WParam == 0x12 && !Disposing && page?.Ready.IsCompletedSuccessfully == true)
            _ = updates?.CheckWhenDueAsync();
        // WM_SETTINGCHANGE, WM_DWMCOMPOSITIONCHANGED, WM_DPICHANGED
        const int dpiChanged = 0x02E0;
        if (message.Msg is 0x001A or 0x031E or dpiChanged && IsHandleCreated && !Disposing && page?.Ready.IsCompletedSuccessfully == true)
            page.Notify("glassAvailable", backdrop.Apply(Handle, backdrop.Current, reset: message.Msg != dpiChanged));
    }

    // Keep the same composition surface at full opacity and during fades.
    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            // Form.TopMost can activate the hidden window when its handle is created.
            const int layered = 0x80000, topMost = 0x8;
            parameters.ExStyle |= layered | topMost;
            return parameters;
        }
    }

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
            RefreshMarkers(clock.ElapsedMilliseconds);
        }
        timer.Start();
        _ = updates?.CheckWhenDueAsync();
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
        if (updates?.Installing == true) return;
        var cursor = Cursor.Position;
        var now = clock.ElapsedMilliseconds;
        var interacting = Control.MouseButtons != MouseButtons.None || tray.ContextMenuStrip!.Visible;
        if (!Visible)
        {
            if (markers == null) return;
            RefreshMarkers(now);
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
                var layout = PanelPlacement.On(screen);
                if (layout != placement || Bounds != layout.Bounds)
                {
                    placement = layout;
                    Bounds = placement.Bounds;
                }
            }
            var inside = placement.Contains(cursor);
            var hold = interacting || device.Pinned || device.Hold;
            if (motion.Opening && edge.ShouldHide(inside, hold, now))
                Conceal(automatic: true);
            else if (!motion.Opening && automaticClose && (inside || hold))
                Reveal(true);
        }
        if (updates != null)
            _ = updates.InstallWhenIdleAsync(!Visible && !interacting && !device.Hold && !edge.Waiting);
        var tracking = edge.Waiting || (automaticClose && Visible);
        timer.Interval = tracking ? 10 : Visible ? 60 : 30;
    }

    private void Reveal(bool byHover = false)
    {
        if (IsDisposed || updates?.Installing == true) return;
        hover = byHover;
        automaticClose = false;
        edge.Opened(byHover);
        if (!Visible || !motion.Opening)
        {
            if (!Visible)
            {
                PositionAt(Cursor.Position);
                // Start behind the edge and measure from the moment the WebView is visible.
                Left = placement.LeftAt(0);
                SetLayeredWindowAttributes(Handle, 0, 1, 2 /* LWA_ALPHA */);
                Show();
            }
            Animate(true);
        }
        if (!byHover) Activate();
    }

    private void Conceal() => Conceal(automatic: false);

    private void Conceal(bool automatic)
    {
        if (!Visible || !motion.Opening) return;
        RefreshMarkers(clock.ElapsedMilliseconds);
        automaticClose = automatic;
        Animate(false);
    }

    private void RefreshMarkers(long now)
    {
        if (markers?.Refresh(now) != true) return;
        markers.Render(now, motion.Opacity);
        RunFrames();
    }

    private void Animate(bool opening)
    {
        var now = clock.Elapsed.TotalMilliseconds;
        motion.Begin(opening, now, PanelMotion.AnimationsEnabled);
        RenderMotion(now);
        RunFrames();
    }

    // One composition clock for the rail, panel position and transparency, even on reversal.
    private async void RunFrames()
    {
        if (animating) return;
        animating = true;
        try
        {
            while (motion.Moving || markers?.Fading == true)
            {
                await Task.Run(WaitForFrame);
                if (IsDisposed || Disposing) return;
                var now = clock.Elapsed.TotalMilliseconds;
                if (motion.Moving) RenderMotion(now);
                else markers?.Render(now, motion.Opacity);
            }
        }
        finally { animating = false; }
    }

    private static void WaitForFrame()
    {
        if (DwmFlush() != 0) Thread.Sleep(15);
    }

    private void RenderMotion(double now)
    {
        motion.Advance(now);
        markers?.Render(now, motion.Opacity);
        if (!motion.Opening && !motion.Moving)
        {
            Hide();
            page.Notify("active", false);
            RefreshMarkers(clock.ElapsedMilliseconds);
            return;
        }
        Left = placement.LeftAt(motion.Progress);
        var alpha = (byte)Math.Max(1, Math.Round(255 * motion.Opacity));
        SetLayeredWindowAttributes(Handle, 0, alpha, 2 /* LWA_ALPHA */);
        if (!motion.Moving)
        {
            page.Notify("active", true);
            _ = updates?.CheckWhenDueAsync();
        }
    }

    private void PositionAt(Point point)
    {
        placement = PanelPlacement.On(Screen.FromPoint(point));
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

    [DllImport("user32.dll")]
    private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, in int value, int size);
}
