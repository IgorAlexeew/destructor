namespace Destructor.Windows;

// All state transitions run on the UI thread. Download I/O is independent of task synchronization.
internal sealed class WindowsUpdates : IDisposable
{
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        BaseAddress = new Uri("https://destructor.lucerna-studio.ru/")
    };
    private readonly UpdateDownloads downloads;
    private readonly CancellationTokenSource lifetime = new();
    private readonly System.Windows.Forms.Timer timer = new();
    private readonly Action<string, string?> notify;
    private readonly Action restart;
    private UpdatePackage? ready;
    private bool checking;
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
    {
        this.notify = notify;
        this.restart = restart;
        var assembly = typeof(WindowsUpdates).Assembly;
        using var input = new StreamReader(assembly.GetManifestResourceStream("ui.update-key.pub")!);
        downloads = new UpdateDownloads(client, Path.Combine(profile, "Updates"), input.ReadToEnd(),
            assembly.GetName().Version!);
        timer.Tick += (_, _) => Check(false);
    }

    public async void Check(bool manual)
    {
        if (Installing || checking)
        {
            if (manual) notify("notice", "Обновление уже проверяется.");
            return;
        }
        timer.Stop();
        checking = true;
        var retry = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromMinutes(8));
        try
        {
            if (manual) notify("notice", "Проверяю обновления…");
            ready = await downloads.FetchAsync(timeout.Token);
            if (lifetime.IsCancellationRequested) return;
            notify("update", ready?.Version.ToString());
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
            checking = false;
            if (!lifetime.IsCancellationRequested)
            {
                timer.Interval = (int)TimeSpan.FromMinutes(retry ? 20 : 360).TotalMilliseconds;
                timer.Start();
            }
        }
    }

    public async Task InstallAsync(string version)
    {
        if (Installing || checking || ready == null || version != ready.Version.ToString())
            throw new InvalidOperationException();
        Installing = true;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(110));
        try
        {
            await UpdateInstaller.StartAsync(downloads.InstallerPath, ready, timeout.Token);
            if (!lifetime.IsCancellationRequested) restart();
        }
        catch
        {
            Installing = false;
            if (!lifetime.IsCancellationRequested)
            {
                ready = null;
                notify("update", null);
                Check(false);
            }
            throw;
        }
    }

    public void Dispose()
    {
        lifetime.Cancel();
        timer.Dispose();
        client.Dispose();
        lifetime.Dispose();
    }
}
