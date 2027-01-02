using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Destructor.Windows;

// Only embedded assets are served. No arbitrary URL, file path or credential is exposed to page code.
internal sealed class LocalPage(WebView2 browser, Device device, Action hide, Func<PanelAppearance, bool>? preview = null)
{
    internal const string Origin = "https://destructor.local/";
    private const string Page = Origin + "index.html";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Task Ready => ready.Task;
    public Func<string, Task>? InstallUpdate { private get; set; }

    public async Task StartAsync()
    {
        var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: device.BrowserPath);
        await browser.EnsureCoreWebView2Async(environment);
        var web = browser.CoreWebView2;
        var settings = web.Settings;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsPinchZoomEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.AreHostObjectsAllowed = false;
        web.NavigationStarting += (_, args) => args.Cancel = args.Uri != Page;
        web.NewWindowRequested += (_, args) => args.Handled = true;
        web.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
        web.DownloadStarting += (_, args) => args.Cancel = true;
        web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All,
            CoreWebView2WebResourceRequestSourceKinds.All);
        web.WebResourceRequested += (_, args) => Serve(environment, args);
        web.WebMessageReceived += Message;
        web.Navigate(Page);
    }

    private static void Serve(CoreWebView2Environment environment, CoreWebView2WebResourceRequestedEventArgs args)
    {
        var url = args.Request.Uri;
        var name = url.StartsWith(Origin, StringComparison.Ordinal) ? url[Origin.Length..] : "";
        var type = Path.GetExtension(name) switch
        {
            ".html" => "text/html",
            ".css" => "text/css",
            ".js" => "text/javascript",
            _ => null
        };
        var file = type != null && args.Request.Method == "GET"
            ? typeof(LocalPage).Assembly.GetManifestResourceStream("ui." + name) : null;
        args.Response = file == null
            ? environment.CreateWebResourceResponse(null, 404, "Not Found", "")
            : environment.CreateWebResourceResponse(file, 200, "OK",
                $"Content-Type: {type}; charset=utf-8\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
    }

    private async void Message(object? sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (args.Source != Page) return;
        long id = 0;
        try
        {
            using var request = JsonDocument.Parse(args.WebMessageAsJson);
            var body = request.RootElement;
            id = body.GetProperty("id").GetInt64();
            var op = body.GetProperty("op").GetString() ?? "";
            if (op == "hide")
            {
                hide();
                Post(new { id, value = true });
                return;
            }

            if (op == "previewAppearance")
            {
                var appearance = PanelAppearance.Parse(body.GetProperty("value"));
                Notify("glassAvailable", preview?.Invoke(appearance) ?? false);
                Post(new { id, value = true });
                return;
            }

            if (op == "installUpdate" && InstallUpdate != null && !device.Hold)
            {
                await InstallUpdate(body.GetProperty("value").GetProperty("version").GetString() ?? "");
                Post(new { id, value = true });
                return;
            }

            var value = await device.DispatchAsync(op, body.GetProperty("value"));
            Post(new { id, value });
            if (op == "init")
                ready.TrySetResult();
        }
        catch (Exception)
        {
            Post(new { id, error = "operation_failed" });
        }
    }

    public void Notify(string name, object? value = null) => Post(new { @event = name, value });

    private void Post(object message)
    {
        if (!browser.IsDisposed && browser.CoreWebView2?.Source == Page)
            browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));
    }
}
