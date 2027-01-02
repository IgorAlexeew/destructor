namespace Destructor.Windows;

// All state transitions run on the UI thread. Download I/O is independent of task synchronization.
internal sealed class WindowsUpdates : IDisposable
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        BaseAddress = new Uri("https://destructor.lucerna-studio.ru/")
    };
    private readonly UpdateDownloads downloads;
    private readonly CancellationTokenSource lifetime = new();
    private readonly System.Windows.Forms.Timer timer = new();
    private readonly Action<string, string?> notify;
    private readonly Action restart;
    private UpdatePackage? ready;
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(10);
    private readonly TimeProvider clock;
    private readonly Func<string, UpdatePackage, bool, CancellationToken, Task> startInstaller;
    private DateTimeOffset? installAfter;
    private string AttemptPath => downloads.InstallerPath + ".attempt";
    private DateTimeOffset nextCheck;
    private Task checking = Task.CompletedTask;
    public bool Installing { get; private set; }

    public static bool IsInstalled
    {
        get
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Destructor", "app");
            return Application.ExecutablePath.Equals(Path.Combine(root, "Destructor.exe"), StringComparison.OrdinalIgnoreCase)
                && File.Exists(Path.Combine(root, "Uninstall.exe"));
        }
    }

    public WindowsUpdates(string profile, Action<string, string?> notify, Action restart)
        : this(InstalledDownloads(profile), notify, restart, TimeProvider.System) { }

    private static UpdateDownloads InstalledDownloads(string profile)
    {
        var assembly = typeof(WindowsUpdates).Assembly;
        using var input = new StreamReader(assembly.GetManifestResourceStream("ui.update-key.pub")!);
        return new UpdateDownloads(Client, Path.Combine(profile, "Updates"), input.ReadToEnd(),
            assembly.GetName().Version!);
    }

    internal WindowsUpdates(UpdateDownloads downloads, Action<string, string?> notify, Action restart, TimeProvider clock,
        Func<string, UpdatePackage, bool, CancellationToken, Task>? startInstaller = null)
    {
        this.downloads = downloads;
        this.notify = notify;
        this.restart = restart;
        this.clock = clock;
        this.startInstaller = startInstaller ?? UpdateInstaller.StartAsync;
        timer.Tick += async (_, _) => await CheckAsync(false);
    }

    public Task CheckWhenDueAsync() =>
        clock.GetUtcNow() >= nextCheck ? CheckAsync(false) : Task.CompletedTask;

    public Task CheckAsync(bool manual)
    {
        if (Installing || !checking.IsCompleted)
        {
            if (manual) notify("notice", "Обновление уже проверяется.");
            return checking;
        }
        return checking = FetchAsync(manual);
    }

    private async Task FetchAsync(bool manual)
    {
        timer.Stop();
        installAfter = null;
        var retry = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromMinutes(8));
        try
        {
            if (manual) notify("notice", "Проверяю обновления…");
            ready = await downloads.FetchAsync(timeout.Token);
            if (lifetime.IsCancellationRequested) return;
            notify("update", ready?.Version.ToString());
            if (ready != null && CanTryAutomatically(ready.Version))
                installAfter = clock.GetUtcNow() + QuietPeriod;
            if (manual) notify("notice", ready == null ? "Установлена последняя версия." : "Обновление готово.");
        }
        catch (Exception)
        {
            retry = true;
            if (manual && !lifetime.IsCancellationRequested)
                notify("notice", "Не удалось проверить обновление. Повтори позже.");
        }
        finally
        {
            if (!lifetime.IsCancellationRequested)
            {
                var delay = TimeSpan.FromMinutes(retry ? 5 : 15);
                nextCheck = clock.GetUtcNow() + delay;
                timer.Interval = (int)delay.TotalMilliseconds;
                timer.Start();
            }
        }
    }

    // A replacement may roll back and restart this same executable. Do not
    // relaunch the failed setup in a loop. A manual retry is always available.
    private bool CanTryAutomatically(Version version)
    {
        try
        {
            return !File.Exists(AttemptPath) || File.ReadAllText(AttemptPath) != version.ToString() ||
                clock.GetUtcNow().UtcDateTime - File.GetLastWriteTimeUtc(AttemptPath) >= TimeSpan.FromHours(1);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public async Task InstallWhenIdleAsync(bool idle)
    {
        if (installAfter == null || !checking.IsCompleted || ready == null || Installing || lifetime.IsCancellationRequested)
            return;
        var now = clock.GetUtcNow();
        if (!idle) installAfter = now + QuietPeriod;
        if (now < installAfter) return;
        try { await InstallAsync(ready, true); }
        catch (Exception)
        {
            if (!lifetime.IsCancellationRequested)
                notify("notice", "Автоматическое обновление не удалось. Можно повторить вручную.");
        }
    }

    public async Task InstallAsync(string version)
    {
        // A scheduled recheck may already be validating the cached installer.
        await checking.WaitAsync(TimeSpan.FromSeconds(15));
        if (Installing || lifetime.IsCancellationRequested || ready == null || version != ready.Version.ToString())
            throw new InvalidOperationException();
        await InstallAsync(ready, false);
    }

    private async Task InstallAsync(UpdatePackage package, bool background)
    {
        installAfter = null;
        Installing = true;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(110));
        try
        {
            if (background) File.WriteAllText(AttemptPath, package.Version.ToString());
            await startInstaller(downloads.InstallerPath, package, background, timeout.Token);
            if (!lifetime.IsCancellationRequested) restart();
        }
        catch
        {
            Installing = false;
            if (!lifetime.IsCancellationRequested) _ = CheckAsync(false);
            throw;
        }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        timer.Dispose();
        lifetime.Dispose();
    }
}
