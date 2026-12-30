using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Destructor.Windows;

internal sealed record Response(int Status, JsonElement? Data, long? Revision);

internal sealed class ApiConnection(Uri address) : IDisposable
{
    private readonly HttpClient http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All
    })
    {
        BaseAddress = address,
        Timeout = TimeSpan.FromSeconds(15),
        MaxResponseContentBufferSize = 8 * 1024 * 1024
    };

    public Uri BaseAddress => http.BaseAddress!;

    public async Task<Session> ExchangeAsync(string code, string verifier)
    {
        using var response = await http.PostAsJsonAsync("auth/yandex/session",
            new { code, codeVerifier = verifier, device = "windows" });
        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadFromJsonAsync<JsonElement>();
        var session = data.GetProperty("session");
        return new Session(data.GetProperty("accessToken").GetString() ?? throw new InvalidDataException(),
            session.GetProperty("id").GetGuid(), session.GetProperty("expiresAt").GetDateTimeOffset());
    }

    public async Task LogoutAsync(Session session)
    {
        using var request = Authorized(session, HttpMethod.Delete, $"auth/sessions/{session.Id:D}");
        using var response = await http.SendAsync(request);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            response.EnsureSuccessStatusCode();
    }

    public async Task<Response> TasksAsync(Session session, JsonElement payload)
    {
        var method = payload.GetProperty("method").GetString();
        var path = payload.GetProperty("path").GetString() ?? "";
        if (!Allowed(method, path))
            throw new InvalidDataException();

        using var request = Authorized(session, new HttpMethod(method!), path);
        if (payload.TryGetProperty("revision", out var rev) && rev.ValueKind != JsonValueKind.Null)
        {
            var tag = new EntityTagHeaderValue($"\"{rev.GetInt64()}\"");
            if (method == "GET")
                request.Headers.IfNoneMatch.Add(tag);
            else
                request.Headers.IfMatch.Add(tag);
        }
        if (payload.TryGetProperty("body", out var body) && method is "POST" or "PUT")
            request.Content = JsonContent.Create(body);

        using var response = await http.SendAsync(request);
        long? revision = long.TryParse(response.Headers.ETag?.Tag.Trim('"'), out var number) ? number : null;
        JsonElement? data = response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created
            ? await response.Content.ReadFromJsonAsync<JsonElement>() : null;
        return new Response((int)response.StatusCode, data, revision);
    }

    private static HttpRequestMessage Authorized(Session session, HttpMethod method, string path)
    {
        var message = new HttpRequestMessage(method, path);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return message;
    }

    internal static bool Allowed(string? method, string path)
    {
        const string item = @"\Atasks/[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}";
        return path.Length < 150 && method switch
        {
            "GET" => Regex.IsMatch(path, @"\Atasks\?view=(required|pile|completed)&offset=[0-9]+&limit=100\z"),
            "POST" => path == "tasks" || Regex.IsMatch(path, item + @"/(complete|reopen(\?position=[1-9][0-9]*)?)\z"),
            "PUT" => Regex.IsMatch(path, item + @"(/placement)?\z"),
            "DELETE" => Regex.IsMatch(path, item + @"\z"),
            _ => false
        };
    }

    public void Dispose() => http.Dispose();
}
