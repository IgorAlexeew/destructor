using Destructor.Application;
using Destructor.Application.Access;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Destructor.Api.Authentication;

public sealed record SignInRequest
{
    public required string Code { get; init; }
    public required string CodeVerifier { get; init; }
    public required ClientDevice Device { get; init; }
}

public sealed record ActiveSessions(Guid CurrentSessionId, IReadOnlyList<DeviceSession> Sessions);

internal static class AuthEndpoints
{
    // This URI is registered by the native apps. The client must match its
    // pending state before it sends its private PKCE verifier to this API.
    private const string AppReturnUri = "ru.lucerna-studio.destructor:/oauth/callback";

    public static void MapAuthEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/v1/auth").WithTags("Вход и устройства");
        auth.AddEndpointFilter(async (context, next) =>
        {
            var headers = context.HttpContext.Response.Headers;
            headers.CacheControl = "no-store";
            headers["Referrer-Policy"] = "no-referrer";
            return await next(context);
        });

        var yandex = auth.MapGroup("/yandex").AllowAnonymous().ProducesProblem(400);
        yandex.MapGet("/start", Authorize).WithName("StartYandexSignIn")
            .WithSummary("Перейти из системного браузера к Яндекс ID с PKCE S256").Produces(302);
        yandex.MapGet("/callback", Callback).WithName("ReturnToDevice")
            .WithSummary("Вернуть одноразовый код и состояние в приложение").Produces(302);
        yandex.MapPost("/session", SignIn).RequireRateLimiting("sign-in")
            .WithName("SignInWithYandex").WithSummary("Подтвердить Яндекс ID и открыть сессию этого аккаунта")
            .Produces<IssuedSession>().ProducesProblem(401).ProducesProblem(403).ProducesProblem(429).ProducesProblem(503);

        var sessions = auth.MapGroup("/sessions").RequireAuthorization().ProducesProblem(401);
        sessions.MapGet("/", (AuthenticatedSession login, SessionService service) =>
                new ActiveSessions(login.Session.Id, service.List(login.Account)))
            .WithName("ListSessions").WithSummary("Получить активные сессии своего аккаунта и ID текущей сессии");
        sessions.MapDelete("/{id:guid}", (Guid id, AuthenticatedSession login, SessionService service) =>
            {
                service.Revoke(login.Account, id);
                return Results.NoContent();
            }).WithName("RevokeSession").WithSummary("Закрыть свою сессию на выбранном устройстве").Produces(204);
    }

    private static IResult Authorize(YandexSettings settings, [FromQuery(Name = "code_challenge")] string challenge,
        string state)
    {
        if (!IsUrlToken(challenge) || !IsUrlToken(state) || challenge == state)
            throw new InvalidQueryException("Требуются независимые code_challenge и state в формате Base64URL.");

        return Results.Redirect(QueryHelpers.AddQueryString("https://oauth.yandex.ru/authorize",
            new Dictionary<string, string?>
            {
                ["response_type"] = "code",
                ["client_id"] = settings.Credentials.ClientId,
                ["force_confirm"] = "yes",
                ["redirect_uri"] = settings.RedirectUri.AbsoluteUri,
                ["scope"] = "login:info",
                ["state"] = state,
                ["code_challenge"] = challenge,
                ["code_challenge_method"] = "S256"
            }));
    }

    private static IResult Callback(HttpRequest request, string state, string? code, string? error)
    {
        if (!IsUrlToken(state) || (code is null) == (error is null)
            || request.Query["code"].Count > 1 || request.Query["error"].Count > 1
            || (error is null && !IsCode(code)))
            throw new InvalidQueryException("Яндекс ID не вернул ожидаемые параметры входа.");

        var destination = QueryHelpers.AddQueryString(AppReturnUri, "state", state);
        destination = error is null
            ? QueryHelpers.AddQueryString(destination, "code", code!)
            : QueryHelpers.AddQueryString(destination, "error", "access_denied");
        return Results.Redirect(destination);
    }

    private static async Task<IResult> SignIn(SignInRequest request, SessionService service, CancellationToken cancellation)
    {
        if (!IsCode(request.Code) || !IsUrlToken(request.CodeVerifier))
            throw new InvalidQueryException("Проверьте код подтверждения и верификатор PKCE.");

        return Results.Ok(await service.SignInAsync(request.Code, request.CodeVerifier, request.Device, cancellation));
    }

    private static bool IsUrlToken(string? value) => value is { Length: 43 }
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    // The provider defines the opaque authorization code. Preserve it verbatim.
    private static bool IsCode(string? value) => value is { Length: > 0 and <= 2048 }
        && !string.IsNullOrWhiteSpace(value) && value.All(c => c is >= ' ' and <= '~');
}
