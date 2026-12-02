using System.Net;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shiny.Extensions.Stores.Repositories;
using Shiny.Net;
using Shiny.Net.Http;
using Shiny.Net.Http.Infrastructure;

// Shiny's managed transfer loop is process-wide (a static "running" flag and a static progress event),
// so tests that run transfers must not overlap.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Shiny.MauiDevFlow.Tests;

/// <summary>
/// The app as the tests see it: Shiny's real <see cref="HttpClientHttpTransferManager"/> registered with
/// <c>AddHttpClientTransfers</c>, a real file-system transfer store in a temp folder, and the named
/// HttpClient pointed at an in-process server. Shiny's startup tasks run, as they do in an app.
/// </summary>
sealed class TransfersTestHost : IAsyncDisposable
{
    readonly string folder;

    TransfersTestHost(PluginHost plugin, TestServer server, string folder)
    {
        Plugin = plugin;
        Server = server;
        this.folder = folder;
    }

    public PluginHost Plugin { get; }
    public TestServer Server { get; }
    public IServiceProvider Services => Plugin.Services;
    public IHttpTransferManager Manager => Services.GetRequiredService<IHttpTransferManager>();
    public AppTransferDelegate AppDelegate => Services.GetRequiredService<AppTransferDelegate>();
    public string DownloadFolder => Path.Combine(folder, "downloads");

    public static async Task<TransfersTestHost> StartAsync(bool withPlugin = true)
    {
        await WaitForIdleAsync();

        var folder = Path.Combine(Path.GetTempPath(), "shiny-devflow-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "downloads"));
        var server = new TestServer();

        var services = new ServiceCollection();
        services.AddLogging();
        // The environment, not the library under test: always online on Wi-Fi, and a store of our own.
        services.AddSingleton<IConnectivity>(new OnlineConnectivity());
        services.AddDefaultRepository(new DirectoryInfo(Path.Combine(folder, "store")));

        services.AddHttpClientTransfers<AppTransferDelegate>();
        services.AddHttpClient(HttpClientHttpTransferProcess.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => server);
        // Shiny's own process, with a short pass interval so resumed transfers are picked up quickly.
        services.AddSingleton(sp => new HttpClientHttpTransferProcess(
            sp.GetRequiredService<ILogger<HttpClientHttpTransferProcess>>(),
            sp.GetRequiredService<IRepository>(),
            sp.GetRequiredService<IConnectivity>(),
            sp,
            sp.GetRequiredService<IHttpClientFactory>(),
            TimeSpan.FromMilliseconds(200)));

        // What the app adds in a debug build. The agent finds the plugin in the services.
        if (withPlugin)
            services.AddShinyHttpTransfersDevFlow();

        var provider = services.BuildServiceProvider();
        await provider.UseShiny();
        return new TransfersTestHost(PluginHost.Start(provider), server, folder);
    }

    public string PathFor(string name) => Path.Combine(DownloadFolder, name);

    public async ValueTask DisposeAsync()
    {
        try
        {
            Server.ReleaseAll();
            await Manager.CancelAll();
        }
        catch
        {
        }
        await WaitForIdleAsync();
        await Plugin.DisposeAsync();
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch
        {
        }
    }

    /// <summary>Waits for Shiny's transfer loop, which is static, to finish from a previous test.</summary>
    static async Task WaitForIdleAsync()
    {
        var running = typeof(HttpClientHttpTransferManager).GetField("isRunning", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("HttpClientHttpTransferManager.isRunning not found; the test host needs updating for this Shiny version.");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((bool)running.GetValue(null)! && DateTime.UtcNow < deadline)
            await Task.Delay(25);
    }
}

public class AppTransferDelegate : IHttpTransferDelegate
{
    public List<string> Completed { get; } = [];
    public List<(string Id, int StatusCode)> Errors { get; } = [];

    public Task OnCompleted(HttpTransferRequest request)
    {
        lock (Completed)
            Completed.Add(request.Identifier);
        return Task.CompletedTask;
    }

    public Task OnError(HttpTransferRequest request, int statusCode, Exception ex)
    {
        lock (Errors)
            Errors.Add((request.Identifier, statusCode));
        return Task.CompletedTask;
    }
}

sealed class OnlineConnectivity : IConnectivity
{
    public ConnectionTypes ConnectionTypes => ConnectionTypes.Wifi;
    public NetworkAccess Access => NetworkAccess.Internet;
    public event EventHandler? Changed { add { } remove { } }
}

/// <summary>
/// An in-process HTTP server for the transfer manager's HttpClient:
/// <list type="bullet">
/// <item><c>/files/{n}</c> returns n bytes with a Content-Length.</item>
/// <item><c>/slow</c> returns 64 KB, sending the first 8 KB and then waiting until released or the request is cancelled.</item>
/// <item><c>/drop</c> sends 8 KB and then fails with an IOException, as a dropped connection does.</item>
/// <item>Anything else is a 404.</item>
/// </list>
/// </summary>
sealed class TestServer : HttpMessageHandler
{
    readonly CancellationTokenSource release = new();

    public List<string> Requests { get; } = [];

    public void ReleaseAll() => release.Cancel();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        lock (Requests)
            Requests.Add($"{request.Method} {path}");

        HttpResponseMessage response;
        if (path.StartsWith("/files/") && int.TryParse(path["/files/".Length..], out var size))
            response = Bytes(new MemoryStream(new byte[size]), size);
        else if (path == "/slow")
            response = Bytes(new ScriptedStream(64 * 1024, 8 * 1024, failAfterFirst: false, release.Token), 64 * 1024);
        else if (path == "/drop")
            response = Bytes(new ScriptedStream(64 * 1024, 8 * 1024, failAfterFirst: true, release.Token), 64 * 1024);
        else
            response = new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("no such file") };

        response.RequestMessage = request;
        return Task.FromResult(response);
    }

    // The client factory rotates handlers; this one lives for the test.
    protected override void Dispose(bool disposing)
    {
    }

    static HttpResponseMessage Bytes(Stream stream, long length)
    {
        var content = new StreamContent(stream);
        content.Headers.ContentLength = length;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    sealed class ScriptedStream(int length, int first, bool failAfterFirst, CancellationToken released) : Stream
    {
        int position;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (position >= length)
                return 0;

            if (position >= first)
            {
                if (failAfterFirst)
                    throw new IOException("connection dropped");

                using var both = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, released);
                try
                {
                    await Task.Delay(Timeout.Infinite, both.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // Released: send the rest.
                }
                cancellationToken.ThrowIfCancellationRequested();
            }

            var limit = position < first ? first : length;
            var count = Math.Min(buffer.Length, limit - position);
            buffer.Span[..count].Clear();
            position += count;
            return count;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position { get => position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
