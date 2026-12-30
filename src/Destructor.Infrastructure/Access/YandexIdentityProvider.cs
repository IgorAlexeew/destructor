using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Destructor.Application.Access;

namespace Destructor.Infrastructure.Access;

public sealed class YandexCredentials(string clientId, string clientSecret)
{
    public string ClientId { get; } = clientId;
    internal string ClientSecret { get; } = clientSecret;
}

public sealed class YandexIdentityProvider(HttpClient http, YandexCredentials credentials) : IIdentityProvider
{
    public string ClientId => credentials.ClientId;

    public async Task<ExternalAccount> IdentifyAsync(string code, string verifier, CancellationToken cancellationToken)
    {
        try
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["client_id"] = credentials.ClientId,
                ["client_secret"] = credentials.ClientSecret,
                ["code_verifier"] = verifier
            });
            using var response = await http.PostAsync("https://oauth.yandex.ru/token", form, cancellationToken);
            CheckStatus(response);
            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
            if (string.IsNullOrWhiteSpace(token?.AccessToken))
                throw new IdentityRejectedException();

            using var request = new HttpRequestMessage(HttpMethod.Get, "https://login.yandex.ru/info?format=json");
            request.Headers.Authorization = new AuthenticationHeaderValue("OAuth", token.AccessToken);
            using var info = await http.SendAsync(request, cancellationToken);
            CheckStatus(info);
            var profile = await info.Content.ReadFromJsonAsync<ProfileResponse>(cancellationToken);
            if (profile?.Id is not { Length: >= 1 and <= 32 } || !profile.Id.All(char.IsAsciiDigit)
                || string.IsNullOrWhiteSpace(profile.ClientId))
                throw new IdentityRejectedException();

            return new ExternalAccount(profile.ClientId, profile.Id);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new IdentityUnavailableException();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or FormatException or IOException)
        {
            throw new IdentityUnavailableException();
        }
    }

    private static void CheckStatus(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new IdentityRejectedException();
        if (!response.IsSuccessStatusCode)
            throw new IdentityUnavailableException();
    }

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string? AccessToken);
    private sealed record ProfileResponse(string? Id, [property: JsonPropertyName("client_id")] string? ClientId);
}
