using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Destructor.Windows;

internal sealed class SignIn(DeviceStorage storage, ApiConnection api)
{
    public const string Scheme = "ru.lucerna-studio.destructor";
    public const string Callback = Scheme + ":/oauth/callback";

    public static void Register()
    {
        using var root = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + Scheme);
        root.SetValue("", "URL:Destructor");
        root.SetValue("URL Protocol", "");
        using var command = root.CreateSubKey(@"shell\open\command");
        command.SetValue("", $"\"{Application.ExecutablePath}\" \"%1\"");
    }

    public Uri Start()
    {
        var state = Encode(RandomNumberGenerator.GetBytes(32));
        var verifier = Encode(RandomNumberGenerator.GetBytes(32));
        storage.Save(new PendingLogin(state, verifier, DateTimeOffset.UtcNow));
        var challenge = Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return new Uri(api.BaseAddress, $"auth/yandex/start?code_challenge={challenge}&state={state}");
    }

    public async Task<Session> FinishAsync(string raw)
    {
        const string prefix = Callback + "?";
        var login = storage.Read<PendingLogin>() ?? throw new InvalidDataException();
        var age = DateTimeOffset.UtcNow - login.CreatedAt;
        if (age < TimeSpan.Zero || age > TimeSpan.FromMinutes(10))
        {
            storage.Forget<PendingLogin>();
            throw new InvalidDataException();
        }
        if (!raw.StartsWith(prefix, StringComparison.Ordinal) || raw.Contains('#') || raw.Length > 8192)
            throw new InvalidDataException();
        var query = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in raw[prefix.Length..].Split('&'))
        {
            var pair = field.Split('=', 2);
            if (pair.Length != 2 || !query.TryAdd(pair[0], WebUtility.UrlDecode(pair[1])))
                throw new InvalidDataException();
        }

        if (query.GetValueOrDefault("state") != login.State)
            throw new InvalidDataException();
        storage.Forget<PendingLogin>();
        if (query.Count != 2 || !query.TryGetValue("code", out var code) || code.Length is 0 or > 2048)
            throw new InvalidDataException();
        return await api.ExchangeAsync(code, login.Verifier);
    }

    private static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
