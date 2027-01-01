using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Destructor.Api.Tasks;
using Destructor.Application;
using Destructor.Domain;
using static Destructor.Api.Tests.ClientCalls;

namespace Destructor.Api.Tests;

public sealed class TaskApiTests
{
    [Fact]
    public async Task EditorSavesAllFieldsAtomicallyAndPreservesManualOrderAcrossDevices()
    {
        using var server = new TestServer();
        using var win = server.Device();
        using var android = server.Device(android: true);
        var task = await win.Change(HttpMethod.Post, "", 0, new { title = "Договор", icon = "document" });
        var path = $"/{task.Item.Id}";
        await android.Change(HttpMethod.Post, "", 1, new { title = "Ещё одно дело" });
        var firstEdit = new { title = "Фото", icon = "camera", list = "required", notes = "В альбом" };
        var updated = await android.Change(HttpMethod.Put, path, 2, firstEdit);
        Assert.Equal(1, updated.Item.Position);
        Assert.Equal(TaskIcon.Camera, updated.Item.Icon);
        Assert.Equal(updated, await win.Change(HttpMethod.Put, path, 3, firstEdit));
        var secondEdit = new { title = "Собрать альбом", icon = "book", list = "pile" };
        using var stale = await win.SendChange(HttpMethod.Put, path, 2, secondEdit);
        await stale.AssertProblem(412, "revision_conflict");
        using var invalid = await win.SendChange(HttpMethod.Put, path, 3,
            new { title = "Не сохранять", list = "pile", icon = "none", position = 2 });
        await invalid.AssertProblem(422, "invalid_position");
        Assert.Equal(updated.Item, (await win.ReadPage("?limit=3")).Items[0]);
        var moved = await win.Change(HttpMethod.Put, path, 3, secondEdit);
        Assert.Equal(4, moved.Revision);
        Assert.Equal(TaskIcon.Book, moved.Item.Icon);
        Assert.Equal(moved.Item, Assert.Single((await android.ReadPage("?view=pile")).Items));
        await android.Change(HttpMethod.Post, path + "/complete", 4);
        Assert.Equal(TaskIcon.Book, Assert.Single((await win.ReadPage("?view=completed")).Items).Icon);
        await win.Change(HttpMethod.Post, path + "/reopen", 5);
        var textOnly = await win.Change(HttpMethod.Put, path + "/text", 6, new { title = "Альбом" });
        Assert.Equal(TaskIcon.Book, textOnly.Item.Icon);
        var cleared = await android.Change(HttpMethod.Put, path, 7, new { title = "Альбом", icon = "none", list = "pile" });
        Assert.Equal(TaskIcon.None, cleared.Item.Icon);
        using var unknown = await win.SendChange(HttpMethod.Put, path, 8, new { title = "X", icon = "other", list = "pile" });
        await unknown.AssertProblem(400, "invalid_request");
    }

    [Fact]
    public async Task EveryIconSurvivesSavingAndReadingOnAnotherDeviceIncludingClearingIt()
    {
        using var server = new TestServer();
        using var windows = server.Device();
        using var android = server.Device(android: true);
        var task = await windows.Change(HttpMethod.Post, "", 0, new { title = "Значок" });
        var icons = Enum.GetValues<TaskIcon>().Where(icon => icon != TaskIcon.None).Append(TaskIcon.None);
        foreach (var icon in icons)
        {
            var name = JsonNamingPolicy.CamelCase.ConvertName(icon.ToString());
            task = await windows.Change(HttpMethod.Put, $"/{task.Item.Id}", task.Revision,
                new { title = "Значок", list = "required", icon = name });
            Assert.Equal(icon, task.Item.Icon);
            var page = await android.ReadPage("?limit=1");
            Assert.Equal(task.Revision, page.Revision);
            Assert.Equal(icon, Assert.Single(page.Items).Icon);
        }
    }

    [Fact]
    public async Task RequiredIsTheDefaultAndTheWidgetCanLimitTheResult()
    {
        using var server = new TestServer();
        using var windows = server.Device();
        using var android = server.Device(android: true);
        var empty = await windows.ReadPage();
        Assert.Equal(0, empty.Revision);
        Assert.Equal(TaskView.Required, empty.View);
        Assert.Empty(empty.Items);

        var first = await windows.Change(HttpMethod.Post, "", 0, new { title = "  Забрать заказ  ", notes = " После 17 " });
        var pile = await windows.Change(HttpMethod.Post, "", 1, new { title = "Разобрать фото", list = "pile" });
        var important = await windows.Change(HttpMethod.Post, "", 2, new { title = "Сдать отчёт", position = 1 });

        var widget = await android.ReadPage("?limit=1");
        Assert.Equal(new ListCounts(2, 1, 0), widget.Counts);
        Assert.Equal(important.Item, Assert.Single(widget.Items));
        Assert.Equal(3, widget.Revision);
        var second = Assert.Single((await android.ReadPage("?offset=1&limit=1")).Items);
        Assert.Equal(first.Item.Id, second.Id);
        Assert.Equal(2, second.Position);
        Assert.Equal("Забрать заказ", second.Title);
        Assert.Equal("После 17", second.Notes);
        Assert.Equal(pile.Item, Assert.Single((await android.ReadPage("?view=pile")).Items));
        Assert.Empty((await android.ReadPage("?view=completed")).Items);

        using var detail = await android.GetAsync($"{TasksUrl}/{first.Item.Id}");
        var result = await Read<ItemResponse>(detail, HttpStatusCode.OK);
        Assert.Equal(second, result.Item);
        Assert.Equal(widget.Revision, result.Revision);
    }

    [Fact]
    public async Task OrderingSurvivesTransfersCompletionUndoEditAndDeletion()
    {
        using var server = new TestServer();
        using var client = server.Device();
        var a = (await client.Change(HttpMethod.Post, "", 0, new { title = "A" })).Item.Id;
        var b = (await client.Change(HttpMethod.Post, "", 1, new { title = "B" })).Item.Id;
        var c = (await client.Change(HttpMethod.Post, "", 2, new { title = "C" })).Item.Id;
        var d = (await client.Change(HttpMethod.Post, "", 3, new { title = "D", list = "pile" })).Item.Id;
        await client.Change(HttpMethod.Put, $"/{a}/placement", 4, new { list = "required", position = 3 });
        Assert.Equal([b, c, a], (await client.ReadPage()).Items.Select(i => i.Id));
        await client.Change(HttpMethod.Put, $"/{a}/placement", 5, new { list = "required", position = 1 });
        await client.Change(HttpMethod.Put, $"/{b}/placement", 6, new { list = "pile", position = 1 });
        Assert.Equal([a, c], (await client.ReadPage()).Items.Select(i => i.Id));
        Assert.Equal([b, d], (await client.ReadPage("?view=pile")).Items.Select(i => i.Id));
        await client.Change(HttpMethod.Put, $"/{d}/placement", 7, new { list = "required", position = 2 });
        Assert.Equal([a, d, c], (await client.ReadPage()).Items.Select(i => i.Id));

        var done = await client.Change(HttpMethod.Post, $"/{d}/complete", 8);
        Assert.NotNull(done.Item.CompletedAt);
        Assert.Null(done.Item.Position);
        Assert.Equal([a, c], (await client.ReadPage()).Items.Select(i => i.Id));
        Assert.Equal(done.Item, Assert.Single((await client.ReadPage("?view=completed")).Items));
        using var invalid = await client.SendChange(HttpMethod.Post, $"/{d}/complete", 9);
        await invalid.AssertProblem(422, "task_completed");

        await client.Change(HttpMethod.Post, $"/{d}/reopen?position=2", 9);
        var edited = await client.Change(HttpMethod.Put, $"/{d}/text", 10, new { title = "D2", notes = "тест" });
        Assert.Equal(2, edited.Item.Position);
        var unchanged = await client.Change(HttpMethod.Put, $"/{d}/text", 11, new { title = "D2", notes = "тест" });
        Assert.Equal(edited, unchanged);

        using var deleted = await client.SendChange(HttpMethod.Delete, $"/{a}", 11);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal("\"12\"", deleted.Headers.ETag?.Tag);
        var active = await client.ReadPage();
        Assert.Equal(["D2", "C"], active.Items.Select(i => i.Title));
        Assert.Equal([1, 2], active.Items.Select(i => i.Position!.Value));
        using var missing = await client.GetAsync($"{TasksUrl}/{a}");
        await missing.AssertProblem(404, "task_not_found");
    }

    [Fact]
    public async Task EqualRevisionsOnDifferentAccountsKeepOrderingHistoryAndCountersIndependent()
    {
        using var server = new TestServer();
        using var first = server.Device();
        using var second = server.Device(android: true, userId: "100002");
        await Task.WhenAll(
            first.Change(HttpMethod.Post, "", 0, new { title = "A" }),
            second.Change(HttpMethod.Post, "", 0, new { title = "B" }));
        var top = await first.Change(HttpMethod.Post, "", 1, new { title = "A1", position = 1 });
        var next = await second.Change(HttpMethod.Post, "", 1, new { title = "B2" });
        Assert.Equal(["A1", "A"], (await first.ReadPage()).Items.Select(i => i.Title));
        Assert.Equal(["B", "B2"], (await second.ReadPage()).Items.Select(i => i.Title));
        await first.Change(HttpMethod.Put, $"/{top.Item.Id}/placement", 2, new { list = "pile" });
        await second.Change(HttpMethod.Post, $"/{next.Item.Id}/complete", 2);
        Assert.Equal(new ListCounts(1, 1, 0), (await first.ReadPage()).Counts);
        Assert.Equal(new ListCounts(1, 0, 1), (await second.ReadPage()).Counts);
        Assert.Empty((await first.ReadPage("?view=completed")).Items);
        Assert.Empty((await second.ReadPage("?view=pile")).Items);
        Assert.Equal(top.Item.Id, Assert.Single((await first.ReadPage("?view=pile")).Items).Id);
        Assert.Equal(next.Item.Id, Assert.Single((await second.ReadPage("?view=completed")).Items).Id);

        await first.Change(HttpMethod.Post, "", 3, new { title = "A2" });
        second.DefaultRequestHeaders.IfNoneMatch.Add(new EntityTagHeaderValue("\"3\""));
        using var unchanged = await second.GetAsync(TasksUrl);
        Assert.Equal(HttpStatusCode.NotModified, unchanged.StatusCode);
        Assert.True(unchanged.Headers.CacheControl!.NoStore && unchanged.Headers.CacheControl.Private);
        Assert.Contains("Authorization", unchanged.Headers.Vary);
    }

    [Fact]
    public async Task ATaskInAnotherAccountIsMissingForEveryOperation()
    {
        using var server = new TestServer();
        using var first = server.Device();
        using var second = server.Device(userId: "100002");
        var original = await first.Change(HttpMethod.Post, "", 0, new { title = "Частная задача" });
        var own = await second.Change(HttpMethod.Post, "", 0, new { title = "Свой список" });
        var path = $"/{original.Item.Id}";
        using var read = await second.GetAsync(TasksUrl + path);
        await read.AssertProblem(404, "task_not_found");
        async Task Missing(HttpMethod method, string action, object? body = null)
        {
            using var response = await second.SendChange(method, path + action, 1, body);
            await response.AssertProblem(404, "task_not_found");
        }
        await Missing(HttpMethod.Put, "", new { title = "Правка", list = "required", icon = "none" });
        await Missing(HttpMethod.Put, "/text", new { title = "Правка" });
        await Missing(HttpMethod.Put, "/placement", new { list = "pile" });
        await Missing(HttpMethod.Post, "/complete");
        await Missing(HttpMethod.Post, "/reopen");
        await Missing(HttpMethod.Delete, "");
        Assert.Equal(original.Item, Assert.Single((await first.ReadPage()).Items));
        Assert.Equal(own.Item, Assert.Single((await second.ReadPage()).Items));
        Assert.Equal(1, (await second.ReadPage()).Revision);
    }

    [Fact]
    public async Task OnlyOneOfTwoDevicesCanCommitTheSameRevision()
    {
        using var server = new TestServer();
        using var windows = server.Device();
        using var android = server.Device(android: true);
        var created = await windows.Change(HttpMethod.Post, "", 0, new { title = "Задача" });
        var id = created.Item.Id;
        var responses = await Task.WhenAll(
            windows.SendChange(HttpMethod.Put, $"/{id}/text", 1, new { title = "С компьютера" }),
            android.SendChange(HttpMethod.Post, $"/{id}/complete", 1));
        using var saved = Assert.Single(responses, r => r.IsSuccessStatusCode);
        using var rejected = Assert.Single(responses, r => !r.IsSuccessStatusCode);
        await rejected.AssertProblem(412, "revision_conflict");
        var applied = await Read<ItemResponse>(saved, HttpStatusCode.OK);
        using var detail = await android.GetAsync($"{TasksUrl}/{id}");
        Assert.Equal(applied, await Read<ItemResponse>(detail, HttpStatusCode.OK));
        Assert.Equal(2, applied.Revision);
    }

    [Fact]
    public async Task PollingWithETagReturnsNoBodyUntilTheListChanges()
    {
        using var server = new TestServer();
        using var client = server.Device();
        client.DefaultRequestHeaders.IfNoneMatch.Add(new EntityTagHeaderValue("\"0\""));
        using var same = await client.GetAsync(TasksUrl);
        Assert.Equal(HttpStatusCode.NotModified, same.StatusCode);
        Assert.Empty(await same.Content.ReadAsByteArrayAsync());
        Assert.Equal("\"0\"", same.Headers.ETag?.Tag);
        await client.Change(HttpMethod.Post, "", 0, new { title = "Задача" });
        Assert.Equal(1, (await client.ReadPage()).Revision);
    }

    [Fact]
    public async Task TasksAndSchemaRequireADeviceSession()
    {
        using var server = new TestServer();
        using var anonymous = server.CreateClient();
        using var health = await anonymous.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        using var denied = await anonymous.GetAsync(TasksUrl);
        await denied.AssertProblem(401, "unauthorized");
        Assert.Equal("Bearer", Assert.Single(denied.Headers.WwwAuthenticate).Scheme);
        anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new string('A', 64));
        using var invalid = await anonymous.SendChange(HttpMethod.Post, "", 0, new { title = "Лишняя задача" });
        await invalid.AssertProblem(401, "unauthorized");
        using var noSchema = await anonymous.GetAsync("/openapi/v1.json");
        await noSchema.AssertProblem(401, "unauthorized");

        using var authorized = server.Device();
        Assert.Empty((await authorized.ReadPage()).Items);
        var spec = await authorized.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        Assert.Equal("bearer", spec.GetProperty("components").GetProperty("securitySchemes").GetProperty("Device")
            .GetProperty("scheme").GetString());
        Assert.Equal(11, spec.GetProperty("paths").EnumerateObject().Count());
    }
}
