using Destructor.Infrastructure.Access;

namespace Destructor.Api.Authentication;

internal sealed record YandexSettings(YandexCredentials Credentials, Uri RedirectUri)
{
    internal const string CallbackPath = "/api/v1/auth/yandex/callback";

    public static YandexSettings Read(IConfiguration config)
    {
        var clientId = config["Yandex:ClientId"];
        var clientSecret = config["Yandex:ClientSecret"];
        var redirect = config["Yandex:RedirectUri"];

        if (clientId is not { Length: >= 8 and <= 128 } || !clientId.All(char.IsAsciiLetterOrDigit))
            throw new InvalidOperationException("Укажите идентификатор приложения в Yandex__ClientId.");
        if (clientSecret is not { Length: >= 1 and <= 512 } || !clientSecret.All(c => c is >= '!' and <= '~'))
            throw new InvalidOperationException("Укажите секрет приложения в Yandex__ClientSecret.");
        if (!Uri.TryCreate(redirect, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo != "" || uri.Host == ""
            || uri.AbsolutePath != CallbackPath || uri.Query != "" || uri.Fragment != "")
            throw new InvalidOperationException($"Для Yandex__RedirectUri нужен HTTPS-адрес с путём {CallbackPath}.");

        return new YandexSettings(new YandexCredentials(clientId, clientSecret), uri);
    }
}
