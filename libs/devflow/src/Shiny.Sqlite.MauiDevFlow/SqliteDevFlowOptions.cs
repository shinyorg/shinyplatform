using Microsoft.Data.Sqlite;

namespace Shiny.Sqlite.MauiDevFlow;

/// <summary>Options for the SQLite DevFlow plugin.</summary>
public sealed class SqliteDevFlowOptions
{
    internal Dictionary<string, string?> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<string, RegisteredDatabase> Databases { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds a folder to search for databases, or replaces a default one: <c>appData</c>, <c>cache</c>,
    /// <c>documents</c> or <c>temp</c>. The defaults come from .NET MAUI's <c>FileSystem</c> when the app has
    /// it, and the platform's conventions otherwise.
    /// </summary>
    public SqliteDevFlowOptions AddFolder(string name, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Folders[name] = path;
        return this;
    }

    /// <summary>Stops searching a default folder.</summary>
    public SqliteDevFlowOptions RemoveFolder(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Folders[name] = null;
        return this;
    }

    /// <summary>
    /// Names a database so tools can refer to it by <paramref name="name"/>. Its path may be anywhere, and the
    /// file doesn't need a database extension. Pass <paramref name="password"/> for a SQLCipher database
    /// when the app ships a SQLCipher provider.
    /// </summary>
    public SqliteDevFlowOptions AddDatabase(string name, string path, string? password = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Databases[name] = new RegisteredDatabase(name, path, password);
        return this;
    }

    /// <summary>File extensions searched for databases. Files are also checked for the SQLite header.</summary>
    public IList<string> Extensions { get; } = [".db", ".sqlite", ".sqlite3", ".db3"];

    /// <summary>How deep below each folder to search for databases.</summary>
    public int SearchDepth { get; set; } = 12;

    /// <summary>
    /// How long a statement waits for the app to release a lock before failing with "database is locked".
    /// The plugin never holds a lock longer than one tool call.
    /// </summary>
    public TimeSpan BusyTimeout { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long one tool call may run before its statement is interrupted. Keep it under the DevFlow
    /// client's 30 second request timeout. A caller disconnecting also interrupts the statement.
    /// </summary>
    public TimeSpan QueryTimeout { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Runs on every connection the plugin opens, before it is used: register collations or functions the
    /// app's schema needs, or issue a key pragma. Must be fast and thread-safe.
    /// </summary>
    public Action<SqliteConnection>? ConfigureConnection { get; set; }

    /// <summary>Only map the tools that read. Off by default.</summary>
    public bool ReadOnly { get; set; }

    /// <summary>How many rows a result returns when the caller does not say.</summary>
    public int DefaultRowLimit { get; set; } = 100;

    /// <summary>The most rows a result returns, whatever the caller asks for.</summary>
    public int MaxRowLimit { get; set; } = 1000;

    /// <summary>Text longer than this many characters, and blobs longer than this many bytes, are cut in results.</summary>
    public int MaxValueLength { get; set; } = 4096;

    /// <summary>How many statement events the plugin keeps. Older ones are dropped.</summary>
    public int Capacity { get; set; } = 500;
}

/// <summary>A database named in <see cref="SqliteDevFlowOptions.AddDatabase"/>.</summary>
sealed record RegisteredDatabase(string Name, string Path, string? Password);
