using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Shiny.FileSystem.MauiDevFlow;

namespace Shiny.MauiDevFlow.Tests;

public sealed class FileSystemPluginTests : IDisposable
{
    const string Ns = FileSystemDevFlowExtension.ExtensionNamespace;

    readonly string root = Path.Combine(Path.GetTempPath(), "files-devflow-" + Guid.NewGuid().ToString("N"));
    readonly string appData;
    readonly string cache;

    public FileSystemPluginTests()
    {
        appData = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
        cache = Directory.CreateDirectory(Path.Combine(root, "cache")).FullName;
    }

    [Fact]
    public async Task Folders_ListTheAppsFolders_WithWhereEachCameFrom()
    {
        await using var host = Start();

        var result = await host.CallAsync(Ns, "folders");
        var folders = result.GetProperty("folders").EnumerateArray().ToList();
        var data = Assert.Single(folders, f => f.Str("name") == "appData");
        Assert.Equal(appData, data.Str("path"));
        Assert.Equal("app", data.Str("source"));
        Assert.True(data.GetProperty("exists").GetBoolean());
        Assert.Contains(folders, f => f.Str("name") == "cache" && f.Str("path") == cache);
        // Removed in the options, so the platform default doesn't come back.
        Assert.DoesNotContain(folders, f => f.Str("name") == "temp");
        Assert.False(result.GetProperty("readOnly").GetBoolean());
    }

    [Fact]
    public async Task Write_ThenRead_RoundTripsText_AndListShowsTheFile()
    {
        await using var host = Start();

        var written = await host.CallAsync(Ns, "write", new { path = "logs/today.txt", content = "héllo wörld" });
        Assert.Equal("logs/today.txt", written.GetProperty("entry").Str("path"));
        Assert.False(written.GetProperty("replaced").GetBoolean());
        Assert.Equal("héllo wörld", File.ReadAllText(Path.Combine(appData, "logs", "today.txt")));

        var read = await host.CallAsync(Ns, "read", new { path = "logs/today.txt" });
        Assert.Equal("text", read.Str("encoding"));
        Assert.Equal("héllo wörld", read.Str("content"));
        Assert.False(read.GetProperty("truncated").GetBoolean());

        var list = await host.CallAsync(Ns, "list", new { recursive = true });
        var entries = list.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal("directory", entries[0].Str("type"));
        Assert.Contains(entries, e => e.Str("path") == "logs/today.txt" && e.GetProperty("size").GetInt64() == Encoding.UTF8.GetByteCount("héllo wörld"));
    }

    [Fact]
    public async Task Read_ReturnsBinaryAsBase64_AndLargeFilesInPieces()
    {
        File.WriteAllBytes(Path.Combine(cache, "blob.bin"), [0, 1, 2, 255]);
        // 'é' is two bytes; a 3 byte read must not split it.
        File.WriteAllText(Path.Combine(cache, "text.txt"), "abéd");
        await using var host = Start();

        var blob = await host.CallAsync(Ns, "read", new { folder = "cache", path = "blob.bin" });
        Assert.Equal("base64", blob.Str("encoding"));
        Assert.Equal(new byte[] { 0, 1, 2, 255 }, Convert.FromBase64String(blob.Str("content")!));

        var first = await host.CallAsync(Ns, "read", new { folder = "cache", path = "text.txt", length = 3 });
        Assert.Equal("ab", first.Str("content"));
        Assert.True(first.GetProperty("truncated").GetBoolean());
        var next = first.GetProperty("offset").GetInt64() + first.GetProperty("length").GetInt32();
        var second = await host.CallAsync(Ns, "read", new { folder = "cache", path = "text.txt", offset = next });
        Assert.Equal("éd", second.Str("content"));
        Assert.False(second.GetProperty("truncated").GetBoolean());
    }

    [Fact]
    public async Task Read_WorksWhileTheAppHasTheFileOpenForWriting()
    {
        var path = Path.Combine(appData, "app.log");
        await using var appStream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        appStream.Write("line 1\n"u8);
        appStream.Flush();
        await using var host = Start();

        var read = await host.CallAsync(Ns, "read", new { path = "app.log" });
        Assert.Equal("line 1\n", read.Str("content"));

        var appended = await host.CallAsync(Ns, "write", new { path = "app.log", content = "line 2\n", append = true });
        Assert.True(appended.GetProperty("appended").GetBoolean());
    }

    [Fact]
    public async Task Paths_CannotLeaveTheFolders()
    {
        File.WriteAllText(Path.Combine(root, "outside.txt"), "secret");
        await using var host = Start();

        var relative = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "read", new { path = "../outside.txt" }));
        Assert.Equal(HttpStatusCode.Forbidden, relative.StatusCode);

        var absolute = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "read", new { path = Path.Combine(root, "outside.txt") }));
        Assert.Equal(HttpStatusCode.Forbidden, absolute.StatusCode);

        var write = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "write", new { path = "../../evil.txt", content = "x" }));
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
    }

    [Fact]
    public async Task AbsolutePaths_InsideAFolder_AreAccepted()
    {
        File.WriteAllText(Path.Combine(cache, "a.json"), "{}");
        await using var host = Start();

        var info = await host.CallAsync(Ns, "info", new { path = Path.Combine(cache, "a.json") });
        Assert.Equal("cache", info.GetProperty("entry").Str("folder"));
        Assert.Equal("a.json", info.GetProperty("entry").Str("path"));
    }

    [Fact]
    public async Task Delete_NeedsRecursiveForADirectoryWithContent_AndNeverDeletesAFolder()
    {
        Directory.CreateDirectory(Path.Combine(appData, "images"));
        File.WriteAllText(Path.Combine(appData, "images", "a.png"), "x");
        await using var host = Start();

        var notEmpty = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "delete", new { path = "images" }));
        Assert.Equal(HttpStatusCode.Conflict, notEmpty.StatusCode);
        Assert.True(Directory.Exists(Path.Combine(appData, "images")));

        await host.CallAsync(Ns, "delete", new { path = "images", recursive = true });
        Assert.False(Directory.Exists(Path.Combine(appData, "images")));

        var folder = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "delete", new { path = "", recursive = true }));
        Assert.Equal(HttpStatusCode.Forbidden, folder.StatusCode);
        var dot = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "delete", new { path = "./", recursive = true }));
        Assert.Equal(HttpStatusCode.Forbidden, dot.StatusCode);
        Assert.True(Directory.Exists(appData));

        var missing = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "delete", new { path = "nope.txt" }));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task MoveAndCopy_WorkWithinAndBetweenFolders()
    {
        File.WriteAllText(Path.Combine(appData, "settings.json"), "{\"a\":1}");
        Directory.CreateDirectory(Path.Combine(appData, "photos", "2026"));
        File.WriteAllText(Path.Combine(appData, "photos", "2026", "p.jpg"), "jpg");
        await using var host = Start();

        await host.CallAsync(Ns, "copy", new { path = "settings.json", toFolder = "cache", to = "backup/settings.json" });
        Assert.True(File.Exists(Path.Combine(appData, "settings.json")));
        Assert.Equal("{\"a\":1}", File.ReadAllText(Path.Combine(cache, "backup", "settings.json")));

        var exists = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "copy", new { path = "settings.json", toFolder = "cache", to = "backup/settings.json" }));
        Assert.Equal(HttpStatusCode.Conflict, exists.StatusCode);

        await host.CallAsync(Ns, "move", new { path = "settings.json", to = "settings.old.json" });
        Assert.False(File.Exists(Path.Combine(appData, "settings.json")));
        Assert.True(File.Exists(Path.Combine(appData, "settings.old.json")));

        await host.CallAsync(Ns, "copy", new { path = "photos", to = "photos-copy" });
        Assert.True(File.Exists(Path.Combine(appData, "photos-copy", "2026", "p.jpg")));

        var intoItself = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "move", new { path = "photos", to = "photos/inner" }));
        Assert.Equal(HttpStatusCode.BadRequest, intoItself.StatusCode);
    }

    [Fact]
    public async Task Find_SearchesEveryFolderByName()
    {
        File.WriteAllText(Path.Combine(appData, "app.db"), "");
        Directory.CreateDirectory(Path.Combine(cache, "deep", "er"));
        File.WriteAllText(Path.Combine(cache, "deep", "er", "cache.DB"), "");
        File.WriteAllText(Path.Combine(cache, "other.txt"), "");
        await using var host = Start();

        var result = await host.CallAsync(Ns, "find", new { pattern = "*.db" });
        var entries = result.GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, e => e.Str("folder") == "appData" && e.Str("path") == "app.db");
        Assert.Contains(entries, e => e.Str("folder") == "cache" && e.Str("path") == "deep/er/cache.DB");
    }

    [Fact]
    public async Task Info_CountsWhatIsInADirectory()
    {
        Directory.CreateDirectory(Path.Combine(appData, "a", "b"));
        File.WriteAllBytes(Path.Combine(appData, "a", "one.bin"), new byte[10]);
        File.WriteAllBytes(Path.Combine(appData, "a", "b", "two.bin"), new byte[5]);
        await using var host = Start();

        var info = await host.CallAsync(Ns, "info", new { path = "a" });
        Assert.Equal(2, info.GetProperty("files").GetInt32());
        Assert.Equal(1, info.GetProperty("directories").GetInt32());
        Assert.Equal(15, info.GetProperty("totalBytes").GetInt64());
    }

    [Fact]
    public async Task Write_RefusesToReplaceWithoutOverwrite_AndAcceptsBase64()
    {
        await using var host = Start();
        await host.CallAsync(Ns, "write", new { path = "b.bin", content = Convert.ToBase64String([9, 8, 7]), encoding = "base64" });
        Assert.Equal(new byte[] { 9, 8, 7 }, File.ReadAllBytes(Path.Combine(appData, "b.bin")));

        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => host.CallAsync(Ns, "write", new { path = "b.bin", content = "x", overwrite = false }));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);

        var replaced = await host.CallAsync(Ns, "write", new { path = "b.bin", content = "x" });
        Assert.True(replaced.GetProperty("replaced").GetBoolean());
        // The staging file used for the replace is gone.
        Assert.Single(Directory.GetFiles(appData));
    }

    [Fact]
    public async Task ReadOnly_MapsOnlyTheReadTools()
    {
        var services = new ServiceCollection();
        services.AddShinyFileSystemDevFlow(o => o.AddFolder("appData", appData).ReadOnly = true);
        await using var host = PluginHost.Start(services.BuildServiceProvider());

        var descriptor = await host.GetExtensionAsync(Ns);
        var tools = descriptor.Tools.Select(t => t.Name).Order().ToList();
        Assert.Equal(["find", "folders", "info", "list", "read"], tools);
    }

    [Fact]
    public void CompleteUtf8Length_DropsOnlyACutSequence()
    {
        var text = Encoding.UTF8.GetBytes("a€"); // € is 3 bytes
        Assert.Equal(4, FileSystemDevFlowExtension.CompleteUtf8Length(text));
        Assert.Equal(1, FileSystemDevFlowExtension.CompleteUtf8Length(text.AsSpan(0, 3)));
        Assert.Equal(1, FileSystemDevFlowExtension.CompleteUtf8Length(text.AsSpan(0, 2)));
        Assert.Equal(0, FileSystemDevFlowExtension.CompleteUtf8Length([]));
    }

    PluginHost Start()
    {
        var services = new ServiceCollection();
        // What the app adds in a debug build. The agent finds the plugin in the services.
        services.AddShinyFileSystemDevFlow(o => o
            .AddFolder("appData", appData)
            .AddFolder("cache", cache)
            .RemoveFolder("temp"));
        return PluginHost.Start(services.BuildServiceProvider());
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(root, true);
        }
        catch (IOException)
        {
        }
    }
}
