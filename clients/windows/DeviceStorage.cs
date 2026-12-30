using System.Security.Cryptography;
using System.Text.Json;

namespace Destructor.Windows;

internal sealed record Session(string AccessToken, Guid Id, DateTimeOffset ExpiresAt);
internal sealed record PendingLogin(string State, string Verifier, DateTimeOffset CreatedAt);
internal sealed record Snapshot(Guid Session, JsonElement Board);

// State, PKCE verifier and task text never live in WebView storage.
internal sealed class DeviceStorage(string directory)
{
    public string BrowserPath => Path.Combine(directory, "WebView");

    public T? Read<T>() where T : class
    {
        var path = FilePath<T>();
        if (!File.Exists(path))
            return null;

        try
        {
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            try { return JsonSerializer.Deserialize<T>(bytes); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            // Profile copied from another account, or an incomplete file.
            return null;
        }
    }

    public void Save<T>(T value) where T : class
    {
        Directory.CreateDirectory(directory);
        var path = FilePath<T>();
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value);
        try
        {
            var data = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(path + ".tmp", data);
            File.Move(path + ".tmp", path, true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            File.Delete(path + ".tmp");
        }
    }

    public void Forget<T>() => File.Delete(FilePath<T>());

    private string FilePath<T>() => Path.Combine(directory, typeof(T).Name + ".dat");
}
