using Microsoft.Win32;

namespace Destructor.Windows;

// This is a Windows profile preference, independent of the current Yandex account.
internal sealed class StartupRegistration(RegistryKey profile, string executable)
{
    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string ValueName = "Destructor";
    private readonly string command = $"\"{Path.GetFullPath(executable)}\" --tray";

    public bool IsEnabled()
    {
        using var key = profile.OpenSubKey(RunKey);
        return IsRegistered(key);
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled && command.Length > 260)
            throw new PathTooLongException();

        using var key = profile.CreateSubKey(RunKey);
        if (IsRegistered(key) == enabled) return;
        if (enabled)
            key.SetValue(ValueName, command, RegistryValueKind.String);
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    private bool IsRegistered(RegistryKey? key)
    {
        var entry = key?.GetValue(ValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (entry == null) return false;
        if (string.Equals(entry as string, command, StringComparison.OrdinalIgnoreCase)) return true;
        // Don't replace or delete the command belonging to a different copy.
        throw new IOException("Startup entry belongs to another installation.");
    }
}
