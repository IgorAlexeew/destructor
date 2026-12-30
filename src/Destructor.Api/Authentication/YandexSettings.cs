using Destructor.Application.Access;

namespace Destructor.Api.Authentication;

internal sealed record YandexSettings(ExternalAccount Owner, Uri RedirectUri)
{
    internal const string CallbackPath = "/api/v1/auth/yandex/callback";

    public static YandexSettings Read(IConfiguration config)
    {
        var clientId = config["Yandex:ClientId"];
        var userId = config["Yandex:OwnerId"];
        var redirect = config["Yandex:RedirectUri"];

        if (clientId is not { Length: >= 8 and <= 128 } || !clientId.All(char.IsAsciiLetterOrDigit))
            throw new InvalidOperationException("Укажите идентификатор приложения в Yandex__ClientId.");
        if (userId is not { Length: >= 1 and <= 32 } || !userId.All(char.IsAsciiDigit))
            throw new InvalidOperationException("Укажите числовой идентификатор владельца в Yandex__OwnerId.");
        if (!Uri.TryCreate(redirect, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo != "" || uri.Host == ""
            || uri.AbsolutePath != CallbackPath || uri.Query != "" || uri.Fragment != "")
            throw new InvalidOperationException($"Для Yandex__RedirectUri нужен HTTPS-адрес с путём {CallbackPath}.");

        return new YandexSettings(new ExternalAccount(clientId, userId), uri);
    }
}
