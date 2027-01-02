using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using Destructor.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace Destructor.Windows.Smoke;

internal sealed class Smoke : Form
{
    private static readonly Uri Api = new("http://127.0.0.1:54176/api/v1/");
    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("destructor-smoke-");
    private readonly WebView2 browser = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Transparent };
    private readonly string? output;
    private readonly DeviceStorage storage;
    private Uri? target;
    private Device NewDevice() => new(storage, new ApiConnection(Api), url => target = url);
    private CoreWebView2 Web => browser.CoreWebView2;
    protected override bool ShowWithoutActivation => true;

    private Smoke(string? output)
    {
        this.output = output;
        storage = new DeviceStorage(folder.FullName);
        if (output != null) Directory.CreateDirectory(output);
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-16000, -16000);
        ClientSize = new Size(414 * DeviceDpi / 96, 684 * DeviceDpi / 96);
        Controls.Add(browser);
        Shown += async (_, _) =>
        {
            try
            {
                TestEdge();
                TestBlurScale();
                await UpdateChecks.RunAsync(Path.Combine(folder.FullName, "Updates"));
                await TestStartupAsync().WaitAsync(TimeSpan.FromSeconds(35));
                await TestHostAsync().WaitAsync(TimeSpan.FromSeconds(55));
                Console.WriteLine("WebView2, startup, appearance, login, storage, CRUD, undo, logout, account switching and activation checks passed.");
            }
            catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; }
            finally { Close(); }
        };
    }

    [STAThread]
    public static void Main(string[] args)
    {
        // Chromium normally suspends animation frames for off-screen windows.
        Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
            "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-features=CalculateNativeWinOcclusion");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using var smoke = new Smoke(args.FirstOrDefault());
        Application.Run(smoke);
        smoke.browser.Dispose();
        for (var i = 0; i < 40 && smoke.folder.Exists; i++)
        {
            try { smoke.folder.Delete(true); break; }
            catch (IOException) { Thread.Sleep(125); }
            catch (UnauthorizedAccessException) { Thread.Sleep(125); }
        }
    }

    private static void Require(bool condition, string step)
    {
        if (!condition) throw new InvalidOperationException(step);
    }

    private static void TestEdge()
    {
        var work = new Rectangle(-1920, 0, 1920, 1040);
        Require(EdgeTrigger.Contains(work, new Point(-3, 520), 1), "edge");
        Require(!EdgeTrigger.Contains(work, new Point(-3, 60), 1), "corner");
        var zone = EdgeTrigger.Zone(work, 1.5);
        var layout = PanelPlacement.At(work, 1.5);
        Require(zone == new Rectangle(-6, 295, 6, 450) && layout.Contains(new Point(-1, 520))
            && !layout.Contains(new Point(0, 520)), "DPI and the edge-to-panel corridor");
        Require(layout.Bounds.Right == work.Right - 18 && work.Contains(layout.Bounds),
            "panel rests inside its monitor");
        var blocked = PanelPlacement.At(work, 1.5, blocked: true);
        Require(layout.LeftAt(0) - layout.LeftAt(1) == 45 && blocked.LeftAt(0) + blocked.Bounds.Width == work.Right,
            "short slide with no spill onto the next monitor");
        var motion = new PanelMotion();
        motion.Begin(true, 0, true);
        motion.Advance(1000d / 60);
        Require(motion.Opacity is > 0 and < .15 && layout.LeftAt(motion.Progress) < layout.LeftAt(0),
            "soft first moving frame at 60 Hz");
        motion.Advance(48);
        Require(motion.Moving && motion.Opacity is > .5 and < .55, "at least half visible in 48 ms");
        motion.Begin(false, 48, true);
        motion.Advance(72);
        var reversing = motion.Progress;
        motion.Begin(true, 72, true);
        Require(reversing is > 0 and < .5 && motion.Progress == reversing, "reverse in place");
        motion.Advance(216);
        Require(!motion.Moving && motion.Progress == 1, "settle");
        motion.Begin(false, 300, true);
        motion.Advance(428);
        Require(!motion.Moving && motion.Progress == 0, "fade out");
        motion.Begin(true, 450, false);
        Require(!motion.Moving && motion.Progress == 1, "instant reveal");
        motion.Begin(false, 500, false);
        Require(!motion.Moving && motion.Progress == 0, "system animations disabled");
        var testZone = EdgeTrigger.Zone(new Rectangle(-16000, -16000, 1920, 1080), 1.5);
        using (var marker = new EdgeMarker { Bounds = testZone })
        {
            var activated = false;
            marker.Activated += (_, _) => activated = true;
            marker.SetAvailable(true, 0);
            marker.Render(180, 0);
            Require(marker.Visible && marker.Opacity > .8, "visible edge at rest");
            marker.Render(200, .5);
            Require(marker.Visible && marker.Opacity is > .41 and < .43, "edge halfway through crossfade");
            marker.Render(220, 1);
            Require(!marker.Visible, "hide rail only once fully faded");
            marker.Render(260, .75);
            Require(marker.Visible && marker.Opacity is > .2 and < .22, "soft edge return");
            marker.Render(320, 0);
            Require(marker.Bounds == testZone && !marker.ShowInTaskbar, "native marker matches the hit area");
            Require(!activated, "the native marker must never take focus");
            using var bitmap = new Bitmap(marker.Width, marker.Height);
            foreach (var (key, color) in PanelPalette.Accents)
            {
                marker.SetColor((PanelAppearance.Default with { Accent = key }).EdgeColor);
                marker.DrawToBitmap(bitmap, marker.ClientRectangle);
                Require(bitmap.GetPixel(3, 225).ToArgb() == color.ToArgb(), $"edge accent {key}");
            }
            marker.SetColor((PanelAppearance.Default with { GrayEdge = true }).EdgeColor);
            foreach (var amount in new[] { 0, .5, 1 })
            {
                marker.Highlight(amount);
                marker.DrawToBitmap(bitmap, marker.ClientRectangle);
                for (var y = 0; y < bitmap.Height; y++)
                {
                    var pixel = bitmap.GetPixel(3, y);
                    Require(pixel.R == pixel.G && pixel.G == pixel.B, "neutral edge including hover");
                }
            }
        }
        var edge = new EdgeTrigger();
        Require(!edge.ShouldShow(true, 1) && !edge.ShouldShow(false, 60)
            && !edge.ShouldShow(true, 80) && !edge.ShouldShow(true, 123)
            && edge.ShouldShow(true, 124), "brief crossings reset the edge dwell");
        edge.Opened(true);
        Require(!edge.ShouldHide(false, true, 5000) && !edge.ShouldHide(false, false, 5001)
            && edge.ShouldHide(false, false, 5651), "pin");
        Require(!edge.ShouldShow(true, 6000) && !edge.ShouldShow(true, 7000), "rearm");
        Require(!Activation.Valid(SignIn.Callback + "?a=1\n"), "activation");
        Require(!ApiConnection.Allowed("GET", "tasks/../auth/sessions"), "routes");
    }

    private async Task TestStartupAsync()
    {
        // Use a disposable subtree rather than this user's login settings.
        var id = $@"Software\DestructorSmoke-{Guid.NewGuid():N}";
        try
        {
            using var profile = Registry.CurrentUser.CreateSubKey(id, true, RegistryOptions.Volatile);
            using var run = profile.CreateSubKey(StartupRegistration.RunKey, true, RegistryOptions.Volatile);
            var exe = Path.Combine(folder.FullName, "Папка с пробелами", "Destructor.exe");
            using var menu = new StartupMenuItem(new StartupRegistration(profile, exe));
            menu.ReadState();
            Require(menu.Enabled && !menu.Checked && run.ValueCount == 0, "startup off by default");
            menu.PerformClick();
            var value = StartupRegistration.ValueName;
            Require(menu.Checked && (string?)run.GetValue(value) == $"\"{exe}\" --tray", "quoted tray command");
            Require(new StartupRegistration(profile, exe).IsEnabled(), "startup persists across instances");
            using var other = new StartupMenuItem(new StartupRegistration(profile, Path.Combine(folder.FullName, "Other.exe")));
            other.ReadState();
            Require(!other.Enabled && other.CheckState == CheckState.Indeterminate, "keep another installation");
            menu.PerformClick();
            Require(!menu.Checked && run.ValueCount == 0, "startup off");
            menu.PerformClick();
            run.DeleteValue(value);
            menu.ReadState();
            Require(!menu.Checked, "refresh startup state on menu open");

            using var device = NewDevice();
            using var panel = new PanelWindow(device, new StartupRegistration(profile, exe));
            var activated = false;
            panel.Activated += (_, _) => activated = true;
            _ = panel.Handle;
            await panel.InitializeAsync("--tray");
            Require(!panel.Visible && !activated, "tray startup keeps the panel hidden without taking focus");
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(id, throwOnMissingSubKey: false); }
    }

    private async Task TestHostAsync()
    {
        using var device = NewDevice();
        await using var backdrop = new PanelBackdrop();
        var page = new LocalPage(browser, device, () => { }, value => backdrop.Apply(Handle, value));
        await page.StartAsync();
        await page.Ready;
        await WaitFor(".login");
        await TakeScreenshotAsync("login");
        page.Notify("notice", "Сессия истекла. Войди снова.");
        await WaitFor(".welcome-copy [role=status]");
        Require(await Web.ExecuteScriptAsync("""
            document.querySelector('#notice').hidden &&
            document.querySelector('.welcome-copy p').textContent.includes('истекла') &&
            document.querySelector('.welcome-copy p').getBoundingClientRect().bottom <
            document.querySelector('.login').getBoundingClientRect().top
            """) == "true", "login message must stay above the button");
        var raw = await LoginAsync(device, page);
        await WaitFor(".hero");
        await TakeScreenshotAsync("main");
        await TestAppearanceAsync(device, page, backdrop);
        await TestFooterAsync();
        await TestScrollingAsync();
        await ClickAsync(".destination[data-list=pile]");
        await ClickAsync(".feed.pile:not([inert]) .row .copy-part");
        await WaitFor(".editor .title");
        await AssertDestinationsAsync("editor");
        await TakeScreenshotAsync("edit");
        page.Notify("appearance");
        await ClickAsync(".appearance [value=frost]");
        await ClickAsync(".appearance .minor");
        await WaitFor("#root[data-theme=night]:not(:has(dialog)) .editor .title");
        Require(await Web.ExecuteScriptAsync("!!document.querySelector('.title').value") == "true", "keep draft on theme preview");
        var installs = new List<string>();
        page.InstallUpdate = version => { installs.Add(version); return Task.CompletedTask; };
        page.Notify("update", "0.1.5.1");
        await Task.Delay(150);
        Require(await Web.ExecuteScriptAsync("!document.querySelector('.update') && !!document.querySelector('.title').value") == "true",
            "background download preserves the editor");
        await ClickAsync("[data-do=cancel]");
        await WaitFor(".update:not(:disabled)");
        await TakeScreenshotAsync("update");
        Require(installs.Count == 0, "no automatic install");
        await ClickAsync(".update");
        await WaitFor("#root:not([inert]) .update:not(:disabled)");
        Require(installs.SequenceEqual(["0.1.5.1"]), "install only the offered version after click");
        page.Notify("update", null);
        await WaitFor(".panel:not(:has(.update))");
        await ClickAsync("[data-list=main]");
        await ClickAsync("[data-do=new]");
        await WaitFor(".title");
        await Web.ExecuteScriptAsync("const title=document.querySelector('.title');" +
            "title.value='Проверить синхронизацию';title.dispatchEvent(new Event('input',{bubbles:true}))");
        await ClickAsync("[data-art=coffee]");
        await ClickAsync("[data-do=icons]");
        await WaitFor(".library[open]");
        Require(await Web.ExecuteScriptAsync("document.querySelectorAll('.library [data-art]').length") == "180",
            "the full icon library is available offline");
        await TakeScreenshotAsync("icons");
        await Web.ExecuteScriptAsync("""
            (()=>{const box=document.querySelector('.library input');
              box.value='стоматолог';box.dispatchEvent(new Event('input',{bubbles:true}))})()
            """);
        await WaitFor(".library [data-art=tooth]");
        Require(await Web.ExecuteScriptAsync("""
            (() => {
                const input = document.querySelector('.library input');
                const enter = new KeyboardEvent('keydown', {key:'Enter', bubbles:true, cancelable:true});
                input.dispatchEvent(enter);
                return enter.defaultPrevented && !document.querySelector('.library[open]');
            })()
            """) == "true", "Enter chooses the search result without reopening the catalogue");
        await WaitFor(".editor .palette [data-art=tooth][aria-pressed=true]");
        await ClickAsync(".commit");
        await WaitFor(".snack");
        var latest = storage.Read<Snapshot>()!.Board.GetProperty("main").EnumerateArray().Last();
        Require(latest.GetProperty("art").GetString() == "tooth", "write library icon");
        Require(latest.GetProperty("title").GetString() == "Проверить синхронизацию", "write title");
        await ClickAsync("[data-do=undo]");
        await WaitFor(".surface:not([inert]) .footer:not(:has(.snack))");
        await ClickAsync(".hero .seal");
        await WaitFor(".snack");
        await ClickAsync("[data-do=undo]");
        await WaitFor(".surface:not([inert]) .footer:not(:has(.snack))");
        using (var reopened = NewDevice())
        {
            var state2 = (InitialState)(await reopened.DispatchAsync("init", default))!;
            Require(state2.SignedIn && state2.Cache.HasValue, "persist");
            var bytes = File.ReadAllBytes(Path.Combine(folder.FullName, "Snapshot.dat"));
            Require(!Encoding.UTF8.GetString(bytes).Contains("title"), "protected snapshot");
        }
        var snapshot = storage.Read<Snapshot>()!;
        await LogoutAsync(page);
        Require(!(await device.AuthorizeAsync(raw)).SignedIn, "one-time login");

        // Simulate an interrupted cleanup. A second account must start empty.
        storage.Save(snapshot);
        await LoginAsync(device, page);
        await WaitFor(".feed.primary .blank");
        var other = storage.Read<Snapshot>()!;
        Require(other.Session != snapshot.Session && other.Board.GetProperty("revision").GetInt64() == 0,
            "independent second account");
        await TakeScreenshotAsync("second-account");
        await LogoutAsync(page);
        await LoginAsync(device, page);
        await WaitFor(".hero");
        var restored = storage.Read<Snapshot>()!;
        Require(restored.Board.GetProperty("main").GetRawText() == snapshot.Board.GetProperty("main").GetRawText(),
            "restore first account");
        await LogoutAsync(page);
    }

    private async Task<string> LoginAsync(Device device, LocalPage page)
    {
        target = null;
        await ClickAsync(".login");
        for (var i = 0; i < 30 && target == null; i++) await Task.Delay(50);
        var url = target ?? throw new InvalidOperationException("login");
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        using var redirect = await http.GetAsync(url);
        var state = HttpUtility.ParseQueryString(url.Query)["state"];
        Require(redirect.StatusCode == HttpStatusCode.Found &&
            redirect.Headers.Location?.Host == "oauth.yandex.ru", "start");
        using var callback = await http.GetAsync(new Uri(Api, $"auth/yandex/callback?state={state}&code=00%2Btest%2FCode%3D"));
        var raw = callback.Headers.Location!.OriginalString;
        Require(!(await device.AuthorizeAsync(raw.Replace(state!, "wrong"))).SignedIn, "state");
        var signedIn = await device.AuthorizeAsync(raw);
        Require(signedIn.SignedIn, signedIn.Error ?? "exchange");
        Require(storage.Read<PendingLogin>() == null, "consumed");
        Require(signedIn.Cache == null, "another login must not inherit a snapshot");
        page.Notify("signedIn", signedIn);
        return raw;
    }

    private async Task LogoutAsync(LocalPage page)
    {
        page.Notify("account");
        await WaitFor("dialog");
        await ClickAsync("button[value=yes]");
        await WaitFor(".login");
        Require(storage.Read<Session>() == null && storage.Read<Snapshot>() == null, "clear account");
    }

    private static void TestBlurScale()
    {
        foreach (var dpi in new uint[] { 96, 120, 144, 168, 192 })
        {
            var values = Enumerable.Range(0, 101).Select(level => GlassLayer.Deviation(level, dpi)).ToArray();
            Require(values[0] == 0 && values.Zip(values.Skip(1)).All(pair => pair.First < pair.Second),
                $"every blur step changes the radius at {dpi} DPI");
            var scale = dpi / 96f;
            Require(values[25] == 2 * scale && values[50] == 6 * scale && values[75] == 12 * scale && values[100] == 20 * scale,
                $"blur preserves the logical size of text and shapes at {dpi} DPI");
        }
    }

    private async Task AssertEdgePickerAsync(PanelAppearance appearance)
    {
        var accent = PanelPalette.Accents[appearance.Accent];
        var gray = (appearance with { GrayEdge = true }).EdgeColor;
        Require(await Web.ExecuteScriptAsync($$"""
            (() => {
                const [a, b] = document.querySelectorAll('.edge-option');
                const bounds = node => node.getBoundingClientRect();
                const middle = box => box.y + box.height / 2;
                const correct = (label, color) => {
                    const radio = label.querySelector('input');
                    const mark = label.querySelector('.edge-mark');
                    for (const animation of mark.getAnimations()) animation.finish();
                    const rail = getComputedStyle(label,'::after');
                    const land = bounds(label.querySelector('.edge-landscape'));
                    return rail.backgroundColor === color && parseFloat(rail.right) > 0 &&
                        Math.abs(2 * parseFloat(rail.top) + parseFloat(rail.height) - land.height) < 1 &&
                        getComputedStyle(mark).opacity === (radio.checked ? '1' : '0') &&
                        getComputedStyle(label).outlineStyle === (radio.checked ? 'solid' : 'none') &&
                        land.width >= 54 && land.height >= 40;
                };
                const caption = bounds(document.querySelector('.edge-caption'));
                const selected = document.querySelector('.edge-option :checked');
                return bounds(a).left - caption.right >= 12 && bounds(b).left - bounds(a).right >= 8 &&
                    Math.abs(middle(bounds(a)) - middle(caption)) <= 1 &&
                    document.querySelector('[data-edge-name]').textContent === selected.getAttribute('aria-label') &&
                    correct(a, 'rgb({{accent.R}}, {{accent.G}}, {{accent.B}})') &&
                    correct(b, 'rgb({{gray.R}}, {{gray.G}}, {{gray.B}})');
            })()
            """) == "true", "landscape previews show the selected edge and both native colours");
    }

    private async Task TestAppearanceAsync(Device device, LocalPage page, PanelBackdrop backdrop)
    {
        var old = JsonSerializer.Deserialize<PanelAppearance>("""{"Theme":"frost","Transparent":true,"Transparency":17}""");
        Require(old == new PanelAppearance("frost", true, 17, "orange", "light"), "keep original Frost on upgrade");
        await WaitFor("#root[data-theme=night][data-mode=dark][data-accent=orange] .hero");
        await ClickAsync(".appearance-button");
        await WaitFor(".appearance [value=night]:checked");
        await WaitFor(".appearance [name=transparency]:disabled");
        await WaitFor(".appearance [name=blur]:disabled");
        await WaitFor(".appearance [name=edge][value=accent]:checked");
        await WaitFor(".appearance [value=dark]:checked");
        await WaitFor(".appearance [value=orange]:checked");
        await AssertEdgePickerAsync(backdrop.Current);
        await TakeScreenshotAsync("theme-picker");
        await ClickAsync(".appearance [value=pine]");
        await ClickAsync(".appearance [name=transparent]");
        await WaitFor("#root[data-theme=pine] .appearance [name=transparency]:enabled");
        await WaitFor(".appearance [name=blur]:enabled");
        await WaitFor(".appearance[style*='height']");
        await TakeScreenshotAsync("theme-preview");
        Require(await Web.ExecuteScriptAsync("""
            (() => {
                const q = s => document.querySelector(s);
                const dialog = q('.appearance'), tabs = q('.route'), settings = q('.settings');
                return dialog.offsetTop >= tabs.getBoundingClientRect().bottom + 12 &&
                    settings.scrollWidth <= settings.clientWidth &&
                    (document.documentElement.dataset.glass === 'off' || settings.scrollHeight <= settings.clientHeight + 1);
            })()
            """) == "true", "full tabs and glass controls fit the normal panel");
        var supported = await Web.ExecuteScriptAsync("document.documentElement.dataset.glass === 'on'") == "true";
        await ClickAsync(".appearance [name=transparent]");
        await WaitFor(".appearance [name=blur]:disabled");
        await ClickAsync(".appearance [name=transparent]");
        await WaitFor(".appearance [name=blur]:enabled");
        if (supported) Require(backdrop.Apply(Handle, backdrop.Current, reset: true), "rebuild glass after a system change");
        await ClickAsync(".appearance [name=edge][value=gray]");
        foreach (var level in new[] { 10, 25, 50, 75, 100 })
        {
            await SetLevelAsync("blur", level);
            Require(backdrop.Current.Blur == level && backdrop.Current.Transparency == 50,
                $"blur {level}% is independent of transparency");
        }
        await SetLevelAsync("transparency", 80);
        await ClickAsync(".appearance [value=light]");
        await ClickAsync(".appearance [value=sage]");
        await WaitFor("#root[data-theme=pine][data-mode=light][data-accent=sage] .theme-dot[data-mode=light]");
        await AssertEdgePickerAsync(backdrop.Current);
        await TakeScreenshotAsync("light-picker");
        if (supported)
        {
            await WaitFor("html[data-glass=on]");
            Require(await Web.ExecuteScriptAsync("""
                [...document.querySelectorAll('.feed:not([inert]) :is(.row,h2),.footer')].every(element =>
                    getComputedStyle(element).backgroundColor === 'rgba(0, 0, 0, 0)')
                """) == "true", "continuous glass under the list and footer");
        }
        Require(backdrop.Current == new PanelAppearance("pine", true, 80, "sage", "light", 100, true) && storage.Read<PanelAppearance>() == null,
            "preview without saving");
        await ClickAsync(".appearance .minor");
        await WaitFor("#root[data-theme=night][data-mode=dark][data-accent=orange]:not(:has(dialog))");
        Require(backdrop.Current == PanelAppearance.Default && storage.Read<PanelAppearance>() == null, "cancel preview");

        page.Notify("appearance");
        await ClickAsync(".appearance [value=light]");
        await ClickAsync(".appearance [value=frost]");
        await ClickAsync(".appearance [name=transparent]");
        await SetLevelAsync("transparency", 58);
        await SetLevelAsync("blur", 0);
        await ClickAsync(".appearance [name=edge][value=gray]");
        await ClickAsync(".appearance [data-save]");
        await WaitFor("#root[data-theme=frost]:not(:has(dialog))");
        var expected = new PanelAppearance("frost", true, 58, Blur: 0, GrayEdge: true);
        Require(backdrop.Current == expected, "clear glass preview matches saved preference");
        using (var reopened = NewDevice())
        {
            var state = (InitialState)(await reopened.DispatchAsync("init", default))!;
            Require(state.Appearance == expected && state.SignedIn, "theme and level survive restart");
        }
        foreach (var invalid in new[] { expected with { Theme = "other" }, expected with { Transparency = 81 },
                     expected with { Blur = -1 }, expected with { Blur = 101 },
                     expected with { Mode = "noon" }, expected with { Accent = "unknown" } })
        {
            try
            {
                await device.DispatchAsync("appearance", JsonSerializer.SerializeToElement(invalid, JsonSerializerOptions.Web));
                throw new InvalidOperationException("Invalid preference accepted");
            }
            catch (InvalidDataException) { }
        }
        Require(storage.Read<PanelAppearance>() == expected, "invalid preferences do not overwrite existing settings");
        await ClickAsync(".hero .task-text");
        await WaitFor("#root[data-translucent] .editor");
        if (supported)
        {
            Require(await Web.ExecuteScriptAsync("""
                getComputedStyle(document.querySelector('.editor')).backgroundColor !== 'rgba(0, 0, 0, 0)' &&
                getComputedStyle(document.querySelector('.panel')).getPropertyValue('--opacity').trim() === '0.42'
                """) == "true", "editor retains glass and its text backing after rerender");
        }
        await ClickAsync(".editor [data-do=cancel]");
        await WaitFor("#root[data-translucent] .hero");
        page.Notify("glassAvailable", false);
        await WaitFor("html[data-glass=off]");
        Require(await Web.ExecuteScriptAsync("getComputedStyle(document.querySelector('.panel')).getPropertyValue('--opacity').trim()==='1'") == "true",
            "unsupported transparency has an opaque fallback");
        await TakeScreenshotAsync("frost");
        await ClickAsync(".appearance-button");
        await WaitFor(".appearance [value=light]:checked");
        await WaitFor(".appearance [name=edge][value=gray]:checked");
        await WaitFor(".appearance [name=blur][aria-valuetext='0%']");
        await AssertEdgePickerAsync(backdrop.Current);
        await ClickAsync(".appearance [name=transparent]");
        await ClickAsync(".appearance [value=dark]");
        await ClickAsync(".appearance [value=pine]");
        await ClickAsync(".appearance [data-save]");
        await WaitFor("#root[data-theme=pine]:not(:has(dialog))");
        await TakeScreenshotAsync("pine");
        var samples = new[] {
            ("night", "orange"), ("frost", "sky"), ("pine", "sage"), ("coal", "silver"),
            ("stone", "sand"), ("ochre", "rose"), ("sea", "sky"), ("plum", "lilac"), ("clay", "rose")
        };
        foreach (var mode in new[] { "light", "dark" })
        {
            foreach (var (theme, accent) in samples)
            {
                await ClickAsync(".appearance-button");
                await ClickAsync($".appearance [value={mode}]");
                await ClickAsync($".appearance [value={theme}]");
                await ClickAsync($".appearance [value={accent}]");
                await ClickAsync(".appearance [data-save]");
                await WaitFor($"#root[data-theme={theme}][data-mode={mode}][data-accent={accent}]:not(:has(dialog))");
                Require(PanelAppearance.Load(storage) == new PanelAppearance(theme, false, 58, accent, mode, 0, true),
                    $"independent {theme} / {mode} / {accent}");
                await TakeScreenshotAsync($"{theme}-{mode}");
            }
        }
        await ClickAsync(".appearance-button");
        await ClickAsync(".appearance [value=orange]");
        await ClickAsync(".appearance [value=night]");
        await ClickAsync(".appearance [data-save]");
        await WaitFor("#root[data-theme=night]:not(:has(dialog))");
        Require(storage.Read<PanelAppearance>() == new PanelAppearance("night", false, 58, Blur: 0, GrayEdge: true),
            "remember both levels while disabled and keep the neutral edge");
    }

    private async Task SetLevelAsync(string name, int value)
    {
        await Web.ExecuteScriptAsync($$"""
            (() => {
                const slider = document.querySelector('.appearance input[name={{name}}]');
                slider.value = {{value}};
                slider.dispatchEvent(new Event('input',{bubbles:true}));
            })()
            """);
        await WaitFor($".appearance [name={name}][aria-valuetext='{value}%']");
    }

    private async Task TestFooterAsync()
    {
        var normal = ClientSize;
        var zoom = browser.ZoomFactor;
        try
        {
            foreach (var scale in new[] { 1, 1.25, 1.5, 1.75, 2 })
            {
                ClientSize = new Size((int)Math.Round(414 * scale), (int)(684 * scale));
                browser.ZoomFactor = scale * 96 / DeviceDpi;
                await Task.Delay(100);
                var percent = (int)(scale * 100);
                var ratio = double.Parse(await Web.ExecuteScriptAsync("devicePixelRatio"), System.Globalization.CultureInfo.InvariantCulture);
                Require(Math.Abs(ratio - scale) < .02, $"WebView2 scale {percent}%");
                await AssertDestinationsAsync($"{percent}%");
                await AssertFooterAsync(percent);
                const string iconCenters = """
                    [...document.querySelectorAll('.footer .old svg,.footer .actions svg')].map(icon=>{
                        const {x,y,width,height} = icon.getBoundingClientRect();
                        return [Math.round(x+width/2), Math.round(y+height/2)];
                    })
                    """;
                var beforeUndo = await Web.ExecuteScriptAsync(iconCenters);
                if (output != null) await TakeScreenshotAsync($"footer-{percent}");
                // Use the real undo renderer without racing its five-second lifetime.
                await Web.ExecuteScriptAsync("import('./view.js').then(view=>view.renderUndo('Перемещено'))");
                await WaitFor(".footer .snack");
                await Web.ExecuteScriptAsync("document.querySelector('.snack').getAnimations().forEach(a=>a.finish())");
                if (output != null) await TakeScreenshotAsync($"undo-{percent}");
                await AssertFooterAsync(percent);
                Require(beforeUndo == await Web.ExecuteScriptAsync(iconCenters), $"Stationary footer icons at {percent}%");
                await Web.ExecuteScriptAsync("document.querySelector('.snack').remove()");
            }
            browser.ZoomFactor = 96d / DeviceDpi;
            foreach (var width in new[] { 345, 300, 284 })
            {
                ClientSize = new Size(width, 535);
                await Task.Delay(100);
                await AssertDestinationsAsync($"{width}px");
            }
        }
        finally
        {
            browser.ZoomFactor = zoom;
            ClientSize = normal;
        }
    }

    private async Task AssertDestinationsAsync(string size)
    {
        Require(await Web.ExecuteScriptAsync("""
            (() => {
                const tabs = [...document.querySelectorAll('.route .destination')];
                const same = (a,b) => Math.abs(a-b) < .1;
                return tabs.length === 2 && tabs.every(tab => {
                    const box = tab.getBoundingClientRect();
                    const rect = selector => tab.querySelector(selector).getBoundingClientRect();
                    const mark = rect('.select-mark'), tick = rect('.select-mark svg');
                    const inset = mark.left - box.left;
                    return inset >= 10 && same(inset, box.bottom-mark.bottom) &&
                        same(mark.width, mark.height) && mark.width >= 16 &&
                        same(mark.left+mark.right, tick.left+tick.right) &&
                        same(mark.top+mark.bottom, tick.top+tick.bottom) &&
                        [...tab.querySelectorAll('.route-title')].every(title => {
                            const label = title.getBoundingClientRect();
                            return same(label.left, mark.left) && mark.top - label.bottom >= 6;
                        });
                });
            })()
            """) == "true", $"List selector insets and check alignment at {size}");
    }

    private async Task AssertFooterAsync(int percent)
    {
        Require(await Web.ExecuteScriptAsync("""
            (() => {
                const f = document.querySelector('.footer');
                const box = e => e.getBoundingClientRect();
                const buttons = [...f.querySelectorAll('button')].map(box).filter(r => r.width > 0);
                if (buttons.length !== 5) return false;
                const center = r => (r.top + r.bottom) / 2;
                const ink = e => [...e.querySelectorAll('svg,.ink')].filter(n => box(n).width > 1);
                const narrow = [...f.querySelectorAll('button')].some(b => {
                    const content = ink(b);
                    if (content.length < 2) return false;
                    return box(content[0]).left - box(b).left < 10 || box(b).right - box(content.at(-1)).right < 10;
                });
                const message = f.querySelector('.snack > span');
                const clear = !message || box(message).width < 2 ||
                    box(f.querySelector('.snack button')).left - box(message).right >= 11;
                return clear && !narrow && box(f).width >= f.scrollWidth - 1 &&
                    buttons.every((r,i) => Math.abs(center(r)-center(box(f))) <= 1 &&
                        (!i || r.left-buttons[i-1].right >= 3));
            })()
            """) == "true", $"Footer spacing at {percent}%");
    }

    private async Task TestScrollingAsync()
    {
        var normal = ClientSize;
        try
        {
            ClientSize = new Size(normal.Width, 526 * DeviceDpi / 96);
            await WaitFor(".feed.anchored .tail.more");
            Require(await Web.ExecuteScriptAsync("""
                (() => {
                    const top = document.querySelector('.hero');
                    const tail = document.querySelector('.tail');
                    const y = top.getBoundingClientRect().top;
                    top.dispatchEvent(new WheelEvent('wheel', {deltaY: 87, bubbles: true, cancelable: true}));
                    const card = top.getBoundingClientRect();
                    return tail.scrollTop > 0 && card.top === y &&
                        card.top >= document.querySelector('.feed').getBoundingClientRect().top &&
                        card.bottom < tail.getBoundingClientRect().top;
                })()
                """) == "true", "scroll without clipping the leading task");
            await WaitFor(".tail.scrolled");
            await TakeScreenshotAsync("scroll");
            await TestNavigationAsync();
        }
        finally { ClientSize = normal; }
    }

    private async Task TestNavigationAsync()
    {
        Require(await Web.ExecuteScriptAsync("""
            (() => {
                const route = document.querySelector('.route');
                const track = document.querySelector('.pages');
                const main = route.querySelector('[data-list=main]');
                const pile = route.querySelector('[data-list=pile]');
                const primary = track.querySelector('.primary');
                const tail = primary.querySelector('.tail');
                const y = tail.scrollTop;
                const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
                const active = page => track.querySelectorAll('.feed:not([inert])').length === 1 &&
                    !page.inert && track.dataset.active === page.dataset.screen;
                pile.click();
                const secondary = track.querySelector('.pile');
                if (!active(secondary) || !primary.inert) return false;
                const slides = secondary.getAnimations();
                if (reduced ? slides.length !== 0 : !slides.some(a => a.transitionProperty === 'transform')) return false;
                for (const motion of slides) motion.currentTime = 125;
                const opacity = () => parseFloat(getComputedStyle(secondary).opacity);
                const mid = opacity();
                main.click();
                if (!active(primary) || !secondary.inert ||
                    (!reduced && (!(mid > 0 && mid < 1) || Math.abs(opacity() - mid) > .02))) return false;
                pile.click();
                main.click();
                return route.isConnected && track.isConnected && main.getAttribute('aria-pressed') === 'true' &&
                    active(primary) && track.querySelector('.pile') === secondary && secondary.inert &&
                    track.querySelector('.primary .tail') === tail && tail.scrollTop === y && y > 0;
            })()
            """) == "true", "interrupting a tab switch preserves the frame, sole active list and scroll position");
        await WaitFor(".primary:not([inert]) .tail.scrolled");
        await ClickAsync("[data-do=history]");
        await WaitFor(".feed.history:not([inert])");
        await ClickAsync(".footer [data-do=cancel]");
        await WaitFor(".primary:not([inert]) .tail.scrolled");
        Require(await Web.ExecuteScriptAsync("""
            [...document.querySelectorAll('.feed')].length === 3 &&
            document.querySelectorAll('.feed[inert]').length === 2 &&
            document.querySelector('.history').inert && document.querySelector('.pile').inert
            """) == "true", "leaving history keeps only the current tab interactive");
    }

    private async Task ClickAsync(string selector)
    {
        await WaitFor(selector);
        await Web.ExecuteScriptAsync($"document.querySelector({JsonSerializer.Serialize(selector)}).click()");
    }

    private async Task WaitFor(string selector)
    {
        for (var i = 0; i < 80; i++)
        {
            if (await Web.ExecuteScriptAsync($"!!document.querySelector({JsonSerializer.Serialize(selector)})") == "true")
                return;
            await Task.Delay(60);
        }
        var debug = await Web.ExecuteScriptAsync("[document.visibilityState,devicePixelRatio,innerWidth,document.querySelector('.hero')?.className,document.querySelector('#notice').textContent]");
        throw new TimeoutException(selector + " " + debug);
    }

    private async Task TakeScreenshotAsync(string name)
    {
        if (output == null) return;
        await Task.Delay(360);
        await using var file = File.Create(Path.Combine(output, $"windows-{name}.png"));
        await Web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, file);
    }
}
