using System.Diagnostics;

namespace Destructor.Windows;

internal static class UpdateInstaller
{
    // The setup signals this instance only after extracting the complete replacement.
    // If the user cancels or extraction fails, the open application stays usable.
    public static async Task StartAsync(string path, UpdatePackage package, bool background, CancellationToken token)
    {
        await using var file = File.OpenRead(path);
        if (!await package.MatchesAsync(file, token) ||
            FileVersionInfo.GetVersionInfo(path).FileVersion != package.Version.ToString())
            throw new InvalidDataException("Installer changed");

        var id = Guid.NewGuid().ToString("N");
        using var extracted = new EventWaitHandle(false, EventResetMode.ManualReset,
            @"Local\Lucerna.Destructor.Update." + id, out var created);
        if (!created) throw new InvalidOperationException();
        token.ThrowIfCancellationRequested();
        var arguments = (background ? "/S /TRAY " : "") + "/UPDATE=" + id;
        using var installer = Process.Start(new ProcessStartInfo(path, arguments)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(path)!
        }) ?? throw new InvalidOperationException();
        while (!extracted.WaitOne(0))
        {
            if (installer.HasExited) throw new InvalidOperationException("Setup ended before handoff");
            await Task.Delay(100, token);
        }
    }
}
