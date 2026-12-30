using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Destructor.Application.Access;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Destructor.Api.Authentication;

internal sealed class DeviceAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    SessionService sessions) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Bearer";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            || !string.Equals(header.Scheme, SchemeName, StringComparison.OrdinalIgnoreCase)
            || header.Parameter is null)
            return Task.FromResult(AuthenticateResult.NoResult());

        var session = sessions.Authenticate(header.Parameter);
        if (session is null)
            return Task.FromResult(AuthenticateResult.Fail("Сессия отсутствует или истекла."));

        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.Id.ToString("D")),
            new Claim(ClaimTypes.Name, session.Device.ToString())
        ], SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = SchemeName;
        return base.HandleChallengeAsync(properties);
    }
}
