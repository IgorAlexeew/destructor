using System.Net;
using System.Net.Http.Json;
using System.Text;
using static Destructor.Api.Tests.ClientCalls;

namespace Destructor.Api.Tests;

public sealed class ValidationTests
{
    [Theory]
    [InlineData("?view=urgent")]
    [InlineData("?view=2")]
    [InlineData("?offset=-1")]
    [InlineData("?limit=101")]
    [InlineData("?limit=0")]
    public async Task InvalidQueriesReturnStructuredErrors(string query)
    {
        using var server = new TestServer();
        using var client = server.Device();
        using var response = await client.GetAsync(TasksUrl + query);
        await response.AssertProblem(400, "invalid_query");
    }

    [Theory]
    [InlineData("{}", 422, "title_required")]
    [InlineData("{\"title\":\"  \"}", 422, "title_required")]
    [InlineData("{\"title\":\"A\",\"position\":0}", 422, "invalid_position")]
    [InlineData("{\"title\":\"A\",\"position\":2}", 422, "invalid_position")]
    [InlineData("{\"title\":\"A\",\"list\":\"urgent\"}", 400, "invalid_request")]
    [InlineData("{\"title\":\"A\",\"list\":1}", 400, "invalid_request")]
    [InlineData("{\"title\":\"A\",\"list\":\"required,pile\"}", 400, "invalid_request")]
    [InlineData("{\"title\":\"A\",\"icon\":\"camera,document\"}", 400, "invalid_request")]
    [InlineData("{\"title\":\"A\",\"icon\":1}", 400, "invalid_request")]
    [InlineData("{\"title\":\"A\",\"prioriy\":3}", 400, "invalid_request")]
    [InlineData("{broken", 400, "invalid_request")]
    [InlineData("null", 400, "invalid_request")]
    public async Task InvalidBodiesNeverChangeTheBoard(string json, int status, string code)
    {
        using var server = new TestServer();
        using var client = server.Device();
        client.DefaultRequestHeaders.IfMatch.ParseAdd("\"0\"");
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(TasksUrl, body);
        await response.AssertProblem(status, code);
        Assert.Equal(0, (await client.ReadPage()).Revision);
    }

    [Theory]
    [InlineData(null, 428, "revision_required")]
    [InlineData("*", 400, "invalid_revision")]
    [InlineData("W/\"0\"", 400, "invalid_revision")]
    [InlineData("\"00\"", 400, "invalid_revision")]
    [InlineData("\"0\", \"1\"", 400, "invalid_revision")]
    [InlineData("\"1\"", 412, "revision_conflict")]
    public async Task WritesNeedAnExactRevision(string? tag, int status, string code)
    {
        using var server = new TestServer();
        using var client = server.Device();
        if (tag != null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", tag);
        using var response = await client.PostAsJsonAsync(TasksUrl, new { title = "Задача" });
        await response.AssertProblem(status, code);
        Assert.Equal(0, (await client.ReadPage()).Revision);
    }

    [Fact]
    public async Task CannotReopenAnActiveTaskOrMoveItWithoutChoosingAList()
    {
        using var server = new TestServer();
        using var client = server.Device();
        var created = await client.Change(HttpMethod.Post, "", 0, new { title = "Первая" });
        var id = created.Item.Id;
        using var reopen = await client.SendChange(HttpMethod.Post, $"/{id}/reopen", 1);
        await reopen.AssertProblem(422, "task_active");
        using var move = await client.SendChange(HttpMethod.Put, $"/{id}/placement", 1, new { position = 1 });
        await move.AssertProblem(400, "invalid_request");
        using var missing = await client.SendChange(HttpMethod.Delete, $"/{Guid.NewGuid()}", 1);
        await missing.AssertProblem(404, "task_not_found");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(1, (await client.ReadPage()).Revision);
    }
}
