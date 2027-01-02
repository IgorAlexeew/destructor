using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Win32;

namespace Destructor.Windows;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length > 1 || args.Length == 1 && args[0] != "--tray" && !Activation.Valid(args[0]))
            return;
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, @"Local\" + Activation.Name, out var first);
        if (!first)
        {
            try { if (args.FirstOrDefault() != "--tray") Activation.Forward(args.FirstOrDefault() ?? ""); }
            catch (Exception e) when (e is IOException or TimeoutException)
            {
                ShowError("Не удалось связаться с открытой панелью. Перезапусти Destructor.");
            }
            return;
        }

        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Destructor");
        try
        {
            using var device = new Device(new DeviceStorage(data),
                new ApiConnection(new Uri("https://destructor.lucerna-studio.ru/api/v1/")), OpenBrowser);
            var startup = new StartupRegistration(Registry.CurrentUser, Application.ExecutablePath);
            using var panel = new PanelWindow(device, startup, new EdgeMarkers(), WindowsUpdates.IsInstalled ? data : null);
            using var shutdown = new CancellationTokenSource();
            _ = panel.Handle;
            panel.BeginInvoke(async () =>
            {
                try
                {
                    _ = Activation.ListenAsync(panel, shutdown.Token);
                    await panel.InitializeAsync(args.FirstOrDefault());
                }
                catch (WebView2RuntimeNotFoundException)
                {
                    ShowError("Установи Microsoft Edge WebView2 Runtime и заново открой Destructor.");
                    Application.Exit();
                }
                catch (Exception)
                {
                    ShowError("Не удалось загрузить панель Destructor. Проверь WebView2 и доступ к локальному профилю.");
                    Application.Exit();
                }
            });
            panel.FormClosed += async (_, _) =>
            {
                try { await panel.ShutdownGlassAsync(); }
                finally { Application.ExitThread(); }
            };
            Application.Run();
            shutdown.Cancel();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowError("Не удалось открыть хранилище Destructor в профиле Windows.");
        }
    }

    private static void OpenBrowser(Uri url)
    {
        SignIn.Register();
        Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true });
    }

    private static void ShowError(string message) =>
        MessageBox.Show(message, "Destructor", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
