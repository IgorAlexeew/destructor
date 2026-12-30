using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Destructor.Api.Tasks;
using Destructor.Application.Access;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Destructor.Api.Tests;

internal sealed class TestServer : WebApplicationFactory<Program>
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("destructor-api-");
    public const string ClientId = "testclient01";
    public const string ClientSecret = "example-test+secret/%=&";
    public const string UserId = "100001";
    public string DatabasePath => Path.Combine(directory.FullName, "test.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("DatabasePath", DatabasePath);
        builder.UseSetting("Yandex:ClientId", ClientId);
        builder.UseSetting("Yandex:ClientSecret", ClientSecret);
        builder.UseSetting("Yandex:RedirectUri", "https://tasks.example.org/api/v1/auth/yandex/callback");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
    }

    public HttpClient Device(bool android = false, string userId = UserId)
    {
        var client = CreateClient();
        var sessions = Services.GetRequiredService<ISessionStore>();
        var now = DateTimeOffset.UtcNow;
        var session = sessions.Issue(new ExternalAccount(ClientId, userId), new DeviceSession(
            Guid.NewGuid(), android ? ClientDevice.Android : ClientDevice.Windows, now, now.AddHours(1)));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && directory.Exists)
            directory.Delete(recursive: true);
    }
}

internal static class ClientCalls
{
    internal const string TasksUrl = "/api/v1/tasks";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    internal static async Task<PageResponse> ReadPage(this HttpClient client, string query = "")
    {
        using var response = await client.GetAsync(TasksUrl + query);
        var page = await Read<PageResponse>(response, HttpStatusCode.OK);
        Assert.Equal($"\"{page.Revision}\"", response.Headers.ETag?.Tag);
        return page;
    }

    internal static async Task<HttpResponseMessage> SendChange(this HttpClient client, HttpMethod method,
        string path, long? revision, object? body = null)
    {
        using var message = new HttpRequestMessage(method, TasksUrl + path);
        if (revision.HasValue)
            message.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{revision}\""));
        if (body != null)
            message.Content = JsonContent.Create(body, options: Json);
        return await client.SendAsync(message);
    }

    internal static async Task<ItemResponse> Change(this HttpClient client, HttpMethod method,
        string path, long revision, object? body = null)
    {
        using var response = await client.SendChange(method, path, revision, body);
        var item = await Read<ItemResponse>(response, path == "" ? HttpStatusCode.Created : HttpStatusCode.OK);
        Assert.Equal($"\"{item.Revision}\"", response.Headers.ETag?.Tag);
        if (path == "")
            Assert.Equal($"{TasksUrl}/{item.Item.Id:D}", response.Headers.Location?.OriginalString);
        return item;
    }

    internal static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode status)
    {
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode} {content}");
        return JsonSerializer.Deserialize<T>(content, Json)!;
    }

    internal static async Task AssertProblem(this HttpResponseMessage response, int status, string code)
    {
        var problem = await Read<JsonElement>(response, (HttpStatusCode)status);
        Assert.Equal(status, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
