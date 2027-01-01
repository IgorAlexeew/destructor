using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Destructor.Api.Tests;

public sealed class OpenApiTests
{
    [Fact]
    public async Task PublishedContractMatchesTheApi()
    {
        using var server = new TestServer();
        using var client = server.Device();
        var json = await client.GetStringAsync("/openapi/v1.json");
        var schema = JsonNode.Parse(json)!;
        var icons = schema["components"]!["schemas"]!["TaskIcon"]!["enum"]!.AsArray();
        Assert.Equal(181, icons.Count);
        Assert.Contains(icons, icon => icon!.GetValue<string>() == "tooth");
        Assert.Contains(icons, icon => icon!.GetValue<string>() == "camera");
        Assert.Contains(icons, icon => icon!.GetValue<string>() == "none");
        var paths = schema["paths"]!;
        Assert.Empty(paths["/api/v1/auth/yandex/session"]!["post"]!["security"]!.AsArray());
        var authHeaders = paths["/api/v1/auth/sessions"]!["get"]!["responses"]!["200"]!["headers"];
        Assert.Null(authHeaders?["ETag"]);
        Assert.NotNull(paths["/api/v1/tasks"]!["get"]!["responses"]!["200"]!["headers"]!["ETag"]);

        var snapshot = SnapshotPath();
        if (Environment.GetEnvironmentVariable("DESTRUCTOR_UPDATE_OPENAPI") == "1")
            await File.WriteAllTextAsync(snapshot, json.ReplaceLineEndings("\n").TrimEnd() + "\n");

        var published = JsonNode.Parse(await File.ReadAllTextAsync(snapshot));
        Assert.True(JsonNode.DeepEquals(published, schema), "Update docs/openapi-v1.json using DESTRUCTOR_UPDATE_OPENAPI=1.");
    }

    private static string SnapshotPath([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", "..", "docs", "openapi-v1.json"));
}
