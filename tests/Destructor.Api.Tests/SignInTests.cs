using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Destructor.Api.Authentication;
using Destructor.Application.Access;
using Destructor.Infrastructure.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using static Destructor.Api.Tests.ClientCalls;

namespace Destructor.Api.Tests;

public sealed class SignInTests
{
    private const string Yandex = "/api/v1/auth/yandex";
    private const string Sessions = "/api/v1/auth/sessions";
    private const string Code = "0123456";
    private static readonly string State = new('s', 43);
    private static readonly string Challenge = new('x', 43);
    private static readonly string Verifier = new('v', 43);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    [Fact]
    public async Task BrowserRedirectsKeepTheStateAndOnlyUseFixedDestinations()
    {
        using var server = new TestServer();
        using var browser = server.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var start = await browser.GetAsync($"{Yandex}/start?code_challenge={Challenge}&state={State}");
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var url = start.Headers.Location!;
        Assert.Equal("https://oauth.yandex.ru/authorize", url.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(url.Query);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal(Challenge, query["code_challenge"]);
        Assert.Equal(State, query["state"]);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("login:info", query["scope"]);
        Assert.Equal("yes", query["force_confirm"]);
        Assert.False(query.ContainsKey("client_secret"));
        Assert.Equal(TestServer.ClientId, query["client_id"]);
        Assert.Equal("https://tasks.example.org/api/v1/auth/yandex/callback", query["redirect_uri"]);
        Assert.True(start.Headers.CacheControl!.NoStore);

        using var callback = await browser.GetAsync($"{Yandex}/callback?state={State}&code={Code}");
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal($"ru.lucerna-studio.destructor:/oauth/callback?state={State}&code={Code}",
            callback.Headers.Location!.OriginalString);
        Assert.Equal("no-referrer", Assert.Single(callback.Headers.GetValues("Referrer-Policy")));
        Assert.True(callback.Headers.CacheControl!.NoStore);

        using var canceled = await browser.GetAsync($"{Yandex}/callback?state={State}&error=denied");
        Assert.Equal($"ru.lucerna-studio.destructor:/oauth/callback?state={State}&error=access_denied",
            canceled.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task InvalidLoginParametersNeverReachTheProvider()
    {
        using var server = new TestServer();
        var provider = new YandexStub();
        using var client = ClientWithProvider(server, provider);
        using var badStart = await client.GetAsync($"{Yandex}/start?code_challenge={State}&state={State}");
        await badStart.AssertProblem(400, "invalid_query");
        using var badCallback = await client.GetAsync($"{Yandex}/callback?state={State}&code=%0A");
        await badCallback.AssertProblem(400, "invalid_query");
        using var repeated = await client.GetAsync($"{Yandex}/callback?state={State}&code={Code}&code={Code}");
        await repeated.AssertProblem(400, "invalid_query");
        using var ambiguous = await client.GetAsync($"{Yandex}/callback?state={State}&code={Code}&error=denied");
        await ambiguous.AssertProblem(400, "invalid_query");
        using var malformed = await client.PostAsJsonAsync($"{Yandex}/session",
            new { code = Code, codeVerifier = "short", device = "android" });
        await malformed.AssertProblem(400, "invalid_query");
        using var missing = await client.PostAsJsonAsync($"{Yandex}/session", new { code = Code, codeVerifier = Verifier });
        await missing.AssertProblem(400, "invalid_request");
        Assert.Equal(0, provider.Calls);
    }

    [Theory]
    [InlineData("0001111")]
    [InlineData("00AZ-_+a/%3D=b&state=keep%20me#?")]
    public async Task AuthorizationCodeSurvivesCallbackAndExchange(string code)
    {
        using var server = new TestServer();
        using var client = ClientWithProvider(server, new YandexStub(expectedCode: code));
        var uri = QueryHelpers.AddQueryString($"{Yandex}/callback?state={State}", "code", code);
        using var callback = await client.GetAsync(uri);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var query = QueryHelpers.ParseQuery(callback.Headers.Location!.Query);
        Assert.Equal(State, Assert.Single(query["state"]));
        var returned = Assert.Single(query["code"]);
        Assert.Equal(code, returned);
        using var login = await client.PostAsJsonAsync($"{Yandex}/session",
            new { code = returned, codeVerifier = Verifier, device = "windows" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task SuccessfulSignInIssuesASeparateRevocableSessionWithoutExposingProviderTokens()
    {
        using var server = new TestServer();
        var provider = new YandexStub();
        using var client = ClientWithProvider(server, provider);
        using var signIn = await SignIn(client);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(2, provider.Calls);
        Assert.True(signIn.Headers.CacheControl!.NoStore);
        var raw = await signIn.Content.ReadAsStringAsync();
        Assert.DoesNotContain(YandexStub.ProviderToken, raw);
        Assert.DoesNotContain("refresh_token", raw);
        Assert.DoesNotContain(TestServer.ClientSecret, raw);
        var issued = JsonSerializer.Deserialize<IssuedSession>(raw, Json)!;
        Assert.Equal(ClientDevice.Android, issued.Session.Device);
        Assert.Equal(TimeSpan.FromDays(90), issued.Session.ExpiresAt - issued.Session.CreatedAt);
        Assert.Equal(64, issued.AccessToken.Length);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", issued.AccessToken);
        var task = await client.Change(HttpMethod.Post, "", 0, new { title = "Согласовать смету" });
        using var windows = server.Device();
        Assert.Equal(task.Item, Assert.Single((await windows.ReadPage()).Items));

        using var listed = await windows.GetAsync(Sessions);
        var devices = await listed.Content.ReadFromJsonAsync<ActiveSessions>(Json);
        Assert.Equal(2, devices!.Sessions.Count);
        Assert.NotEqual(issued.Session.Id, devices.CurrentSessionId);
        Assert.DoesNotContain(issued.AccessToken, await listed.Content.ReadAsStringAsync());

        var stored = Encoding.ASCII.GetString(await File.ReadAllBytesAsync(server.DatabasePath));
        Assert.DoesNotContain(issued.AccessToken, stored);
        Assert.DoesNotContain(YandexStub.ProviderToken, stored);
        Assert.DoesNotContain(TestServer.ClientSecret, stored);

        using var revoke = await windows.DeleteAsync($"{Sessions}/{issued.Session.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        using var afterLogout = await client.GetAsync(TasksUrl);
        await afterLogout.AssertProblem(401, "unauthorized");
        Assert.Equal(1, (await windows.ReadPage()).Revision);
    }

    [Theory]
    [InlineData("otheruser", "testclient01", 200, 401, "identity_rejected")]
    [InlineData("", "testclient01", 200, 401, "identity_rejected")]
    [InlineData("100002", "", 200, 401, "identity_rejected")]
    [InlineData("100001", "otherclient", 200, 403, "account_denied")]
    [InlineData("100001", "testclient01", 400, 401, "identity_rejected")]
    [InlineData("100001", "testclient01", 503, 503, "identity_unavailable")]
    [InlineData("100001", "testclient01", 302, 503, "identity_unavailable")]
    public async Task InvalidProfileOrFailedProviderCannotOpenASession(string userId, string clientId,
        int providerStatus, int status, string code)
    {
        using var server = new TestServer();
        var provider = new YandexStub(userId, clientId, (HttpStatusCode)providerStatus);
        using var client = ClientWithProvider(server, provider);
        using var response = await SignIn(client);
        await response.AssertProblem(status, code);
        Assert.DoesNotContain(YandexStub.ProviderToken, await response.Content.ReadAsStringAsync());
        using var authorized = server.Device();
        var list = await authorized.GetFromJsonAsync<ActiveSessions>(Sessions, Json);
        Assert.Single(list!.Sessions);
    }

    [Fact]
    public async Task DifferentYandexLoginsHaveSeparateTasksAndCannotRevokeEachOthersDevices()
    {
        using var server = new TestServer();
        var provider = new YandexStub();
        using var client = ClientWithProvider(server, provider);
        async Task<IssuedSession> Login(string userId)
        {
            provider.UserId = userId;
            client.DefaultRequestHeaders.Authorization = null;
            using var response = await SignIn(client);
            var session = await Read<IssuedSession>(response, HttpStatusCode.OK);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
            return session;
        }

        var first = await Login(TestServer.UserId);
        var task = await client.Change(HttpMethod.Post, "", 0, new { title = "Моя задача" });
        var second = await Login("100002");
        Assert.Empty((await client.ReadPage()).Items);
        var other = await client.Change(HttpMethod.Post, "", 0, new { title = "Другая задача" });
        var devices = await client.GetFromJsonAsync<ActiveSessions>(Sessions, Json);
        Assert.Equal(second.Session, Assert.Single(devices!.Sessions));
        Assert.Equal(second.Session.Id, devices.CurrentSessionId);
        using var revoke = await client.DeleteAsync($"{Sessions}/{first.Session.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(other.Item, Assert.Single((await client.ReadPage()).Items));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.AccessToken);
        Assert.Equal(task.Item, Assert.Single((await client.ReadPage()).Items));
        await Login(TestServer.UserId);
        Assert.Equal(task.Item, Assert.Single((await client.ReadPage()).Items));
        Assert.Equal(2, (await client.GetFromJsonAsync<ActiveSessions>(Sessions, Json))!.Sessions.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid secret")]
    public void MissingOrMalformedClientSecretPreventsStartupWithoutRevealingIt(string secret)
    {
        using var server = new TestServer();
        using var app = server.WithWebHostBuilder(builder => builder.UseSetting("Yandex:ClientSecret", secret));
        var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());
        Assert.Contains("Yandex__ClientSecret", error.Message);
        if (secret.Length > 0) Assert.DoesNotContain(secret, error.ToString());
    }

    [Fact]
    public async Task RepeatedSignInRequestsAreLimitedWithoutBlockingTaskReads()
    {
        using var server = new TestServer();
        var provider = new YandexStub(status: HttpStatusCode.BadRequest);
        using var client = ClientWithProvider(server, provider);
        for (var attempt = 0; attempt < 20; attempt++)
        {
            using var failed = await SignIn(client);
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }
        using var limited = await SignIn(client);
        await limited.AssertProblem(429, "rate_limited");
        Assert.Equal(20, provider.Calls);
        using var tasks = await client.GetAsync(TasksUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, tasks.StatusCode);
    }

    [Fact]
    public void SessionsRemainBoundToTheProviderAccountUntilExpiryAcrossRestarts()
    {
        using var server = new TestServer();
        var store = server.Services.GetRequiredService<ISessionStore>();
        var owner = new ExternalAccount(TestServer.ClientId, TestServer.UserId);
        var now = DateTimeOffset.UtcNow;
        var issued = store.Issue(owner, new DeviceSession(Guid.NewGuid(), ClientDevice.Android, now, now.AddMinutes(2)));
        var reopened = new SqliteSessionStore(new Infrastructure.SqliteDatabase(server.DatabasePath));
        var other = owner with { UserId = "222" };
        Assert.Empty(reopened.List(other, now));
        reopened.Revoke(other, issued.Session.Id);
        Assert.Equal(new AuthenticatedSession(owner, issued.Session), reopened.Find(owner.ClientId, issued.AccessToken, now));
        Assert.Null(reopened.Find("newclient", issued.AccessToken, now));
        Assert.Null(reopened.Find(owner.ClientId, issued.AccessToken, issued.Session.ExpiresAt));
        Assert.Empty(reopened.List(owner, issued.Session.ExpiresAt));
    }

    private static HttpClient ClientWithProvider(TestServer server, YandexStub stub) =>
        server.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
                services.AddHttpClient<IIdentityProvider, YandexIdentityProvider>()
                    .ConfigurePrimaryHttpMessageHandler(() => stub)))
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static Task<HttpResponseMessage> SignIn(HttpClient client) => client.PostAsJsonAsync(
        $"{Yandex}/session", new { code = Code, codeVerifier = Verifier, device = "android" });

    private sealed class YandexStub(string user = TestServer.UserId, string client = TestServer.ClientId,
        HttpStatusCode status = HttpStatusCode.OK, string expectedCode = Code) : HttpMessageHandler
    {
        public const string ProviderToken = "test-provider-token";
        public int Calls { get; private set; }
        public string UserId { get; set; } = user;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Calls++;
            if (request.Method == HttpMethod.Post)
            {
                Assert.Equal("https://oauth.yandex.ru/token", request.RequestUri!.AbsoluteUri);
                var fields = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellation));
                Assert.Equal("authorization_code", fields["grant_type"]);
                Assert.Equal(TestServer.ClientId, fields["client_id"]);
                Assert.Equal(expectedCode, fields["code"]);
                Assert.Equal(Verifier, fields["code_verifier"]);
                Assert.Equal(TestServer.ClientSecret, fields["client_secret"]);
                return new HttpResponseMessage(status)
                {
                    Content = JsonContent.Create(new { access_token = ProviderToken, refresh_token = "test-refresh-token" })
                };
            }

            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://login.yandex.ru/info?format=json", request.RequestUri!.AbsoluteUri);
            Assert.Equal($"OAuth {ProviderToken}", request.Headers.Authorization?.ToString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { id = UserId, client_id = client })
            };
        }
    }
}
