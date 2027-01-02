using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Destructor.Windows;

namespace Destructor.Windows.Smoke;

internal sealed class UpdateChecks : HttpMessageHandler
{
    private static readonly byte[] Installer = "MZ test fixture"u8.ToArray();
    private byte[] feed = [];
    private byte[] download = Installer;
    private int requests, descriptions;

    private sealed class TestClock : TimeProvider
    {
        public int Minutes { get; set; }
        public int Seconds { get; set; }
        private readonly DateTimeOffset start = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => start.AddMinutes(Minutes).AddSeconds(Seconds);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token)
    {
        if (req.Headers.Authorization != null || req.Method != HttpMethod.Get)
            throw new InvalidOperationException("Updates must not send account credentials");
        if (req.RequestUri!.AbsolutePath == "/updates.json") descriptions++;
        var data = req.RequestUri.AbsoluteUri switch
        {
            "https://updates.example.org/updates.json" => feed,
            "https://updates.example.org/destructor-setup-x64.exe" => CountDownload(),
            _ => throw new InvalidOperationException("Unexpected update path")
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });
    }

    private byte[] CountDownload()
    {
        requests++;
        return download;
    }

    private static byte[] Sign(RSA key, string version, bool corrupt = false)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            format = 1,
            windows = new { version, size = Installer.Length, sha256 = Convert.ToHexString(SHA256.HashData(Installer)) }
        });
        var signature = key.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (corrupt) signature[0] ^= 1;
        return JsonSerializer.SerializeToUtf8Bytes(new { payload, signature });
    }

    public static async Task RunAsync(string directory)
    {
        using var key = RSA.Create(3072);
        var handler = new UpdateChecks();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://updates.example.org/") };
        var source = new UpdateDownloads(client, directory, key.ExportSubjectPublicKeyInfoPem(), new Version(0, 1, 4, 1));
        foreach (var version in new[] { "0.1.3.8", "0.1.4.1" })
        {
            handler.feed = Sign(key, version);
            if (await source.FetchAsync(default) != null || handler.requests > 0) throw new Exception("Downgrade");
        }
        async Task RejectAsync()
        {
            try { await source.FetchAsync(default); }
            catch (Exception e) when (e is InvalidDataException or HttpRequestException)
            {
                if (!File.Exists(source.InstallerPath) && !File.Exists(source.InstallerPath + ".part")) return;
            }
            throw new Exception("Untrusted update was not discarded");
        }
        handler.feed = new byte[UpdatePackage.FeedLimit + 1];
        await RejectAsync();
        handler.feed = Sign(key, "0.1.5.1", true);
        await RejectAsync();
        if (handler.requests != 0) throw new Exception("Download before signature check");
        handler.feed = Sign(key, "0.1.5.1");
        foreach (var bad in new[] { Installer[..^1], new byte[Installer.Length], new byte[Installer.Length+1] })
        {
            handler.download = bad;
            await RejectAsync();
        }

        handler.download = Installer;
        var ready = await source.FetchAsync(default);
        if (ready?.Version != new Version(0, 1, 5, 1) || await source.FetchAsync(default) != ready || handler.requests != 4)
            throw new Exception("Cache reuse failed");
        File.WriteAllBytes(source.InstallerPath, new byte[Installer.Length]);
        try
        {
            await UpdateInstaller.StartAsync(source.InstallerPath, ready, true, default);
            throw new Exception("Changed installer accepted");
        }
        catch (InvalidDataException) { }
        await source.FetchAsync(default);
        if (handler.requests != 5 || !Installer.SequenceEqual(File.ReadAllBytes(source.InstallerPath)))
            throw new Exception("Corrupt cache was not replaced");
        var clock = new TestClock();
        var announcements = new List<string?>();
        void Notify(string name, string? value)
        {
            if (name == "update") announcements.Add(value);
        }
        var launches = new List<bool>();
        var restarts = 0;
        var extracted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task StartInstaller(string path, UpdatePackage package, bool background, CancellationToken token)
        {
            if (path != source.InstallerPath || package != ready) throw new Exception("Wrong setup");
            launches.Add(background);
            return extracted.Task.WaitAsync(token);
        }
        WindowsUpdates Create() => new(source, Notify, () => restarts++, clock, StartInstaller);
        using var updates = Create();
        handler.descriptions = 0;
        handler.feed = Sign(key, "0.1.4.1");
        await updates.CheckWhenDueAsync();
        clock.Minutes = 14;
        await updates.CheckWhenDueAsync();
        if (handler.descriptions != 1 || announcements is not [null]) throw new Exception("Repeated show checks");
        handler.feed = [];
        clock.Minutes = 15;
        await updates.CheckWhenDueAsync();
        clock.Minutes = 19;
        await updates.CheckWhenDueAsync();
        if (handler.descriptions != 2 || announcements.Count != 1) throw new Exception("Retry backoff");
        handler.feed = Sign(key, "0.1.5.1");
        clock.Minutes = 20;
        await Task.WhenAll(updates.CheckWhenDueAsync(), updates.CheckWhenDueAsync());
        if (handler.descriptions != 3 || handler.requests != 6 || announcements is not [null, "0.1.5.1"])
            throw new Exception("Missing or repeated background update");
        await updates.CheckAsync(true);
        if (handler.descriptions != 4 || handler.requests != 6) throw new Exception("Manual recheck and cache reuse");
        clock.Seconds = 9;
        await updates.InstallWhenIdleAsync(true);
        await updates.InstallWhenIdleAsync(false);
        clock.Seconds = 18;
        await updates.InstallWhenIdleAsync(true);
        if (launches.Count != 0) throw new Exception("Interrupted an interaction");
        clock.Seconds = 19;
        var pending = updates.InstallWhenIdleAsync(true);
        await updates.InstallWhenIdleAsync(true);
        await updates.CheckAsync(false);
        if (launches is not [true] || restarts != 0 || !updates.Installing || handler.descriptions != 4)
            throw new Exception("Repeated or premature handoff");
        extracted.SetResult();
        await pending;
        if (restarts != 1) throw new Exception("Missing restart after extraction");

        // A rollback can start the old app. Automatic retries must be spaced out, manual retries still work.
        using var rollback = Create();
        await rollback.CheckWhenDueAsync();
        clock.Minutes = 21;
        await rollback.InstallWhenIdleAsync(true);
        if (launches.Count != 1) throw new Exception("Restart loop");
        await rollback.InstallAsync("0.1.5.1");
        if (launches is not [true, false] || restarts != 2) throw new Exception("Missing manual retry");
        clock.Minutes = 61;
        using var retry = Create();
        await retry.CheckWhenDueAsync();
        clock.Seconds += 10;
        await retry.InstallWhenIdleAsync(true);
        if (launches is not [true, false, true]) throw new Exception("Missing automatic retry");
        Console.WriteLine("Signed updates, cache, idle delay, handoff, rollback and retry checks passed.");
    }
}
