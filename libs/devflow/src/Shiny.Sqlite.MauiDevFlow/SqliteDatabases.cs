using System.Text;
using Shiny.MauiDevFlow;

namespace Shiny.Sqlite.MauiDevFlow;

/// <summary>Finds the app's SQLite databases and resolves the names tools are given.</summary>
sealed class SqliteDatabases(SqliteDevFlowOptions options)
{
    static readonly byte[] Header = Encoding.ASCII.GetBytes("SQLite format 3\0");

    // Resolved on first use: .NET MAUI's FileSystem is not ready while the app's services are being built.
    readonly Lazy<IReadOnlyList<AppFolder>> folders = new(() => AppFolders.Resolve(options.Folders));

    public IReadOnlyList<AppFolder> Folders => folders.Value;

    /// <summary>
    /// The databases named in the options, then every SQLite file in the folders. With
    /// <paramref name="anyExtension"/>, every file is checked for the SQLite header, not only those with a
    /// database extension.
    /// </summary>
    public List<DatabaseFile> Scan(string? folderName, bool anyExtension)
    {
        var searched = folderName is null
            ? Folders
            : Folders.Where(f => f.Name.Equals(folderName, StringComparison.OrdinalIgnoreCase)).ToList();

        var registered = options.Databases.Values
            .Select(d => Describe(new FileInfo(AppFolders.Normalize(d.Path)), d.Name, registered: true))
            .ToList();
        var registeredPaths = registered.Select(d => d.FullPath).ToHashSet();

        var enumeration = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = options.SearchDepth,
            IgnoreInaccessible = true,
            AttributesToSkip = 0
        };
        var found = searched
            .Where(f => Directory.Exists(f.Path))
            .SelectMany(f => new DirectoryInfo(f.Path).EnumerateFiles("*", enumeration))
            .Where(f => anyExtension || HasDatabaseExtension(f))
            .Where(IsSqlite)
            .Where(f => !registeredPaths.Contains(f.FullName))
            .DistinctBy(f => f.FullName)
            .Select(f => Describe(f, null, registered: false))
            .OrderBy(d => d.Folder, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Path, StringComparer.OrdinalIgnoreCase);

        return [.. registered, .. found];
    }

    /// <summary>
    /// Resolves a <c>database</c> parameter: a name from <see cref="SqliteDevFlowOptions.AddDatabase"/>, a
    /// path inside a folder such as <c>appData/app.db</c>, an absolute path inside a folder, or a file name
    /// found by <see cref="Scan"/> when only one database has it.
    /// </summary>
    public (DatabaseTarget? Target, string? Error, int Status) Resolve(string? database, string? password)
    {
        if (database is null)
            return (null, "Pass the database in 'database': a name or path from the databases tool.", 400);

        if (options.Databases.TryGetValue(database, out var named))
            return Existing(named.Name, AppFolders.Normalize(named.Path), password ?? named.Password);

        if (Path.IsPathFullyQualified(database))
        {
            var full = AppFolders.Normalize(database);
            var registered = options.Databases.Values.FirstOrDefault(d => AppFolders.PathEquals(AppFolders.Normalize(d.Path), full));
            if (registered is not null)
                return Existing(registered.Name, full, password ?? registered.Password);
            return AppFolders.Owner(Folders, full) is { } owner
                ? Existing(Display(owner, full), full, password)
                : (null, $"'{database}' is outside the app's folders. Add it with AddDatabase to open it.", 403);
        }

        var slash = database.Replace('\\', '/').IndexOf('/');
        if (slash > 0)
        {
            var folder = Folders.FirstOrDefault(f => f.Name.Equals(database[..slash], StringComparison.OrdinalIgnoreCase));
            if (folder is null)
                return (null, $"No folder named '{database[..slash]}'. Folders: {string.Join(", ", Folders.Select(f => f.Name))}.", 404);
            var full = AppFolders.Combine(folder, database[(slash + 1)..]);
            return full is null
                ? (null, $"'{database}' leaves the {folder.Name} folder.", 403)
                : Existing(Display(folder, full), full, password);
        }

        var matches = Scan(null, anyExtension: false)
            .Where(d => Path.GetFileName(d.FullPath).Equals(database, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return matches.Count switch
        {
            1 => Existing(matches[0].Name, matches[0].FullPath, password),
            0 => (null, $"No database named '{database}'. Call the databases tool to list them.", 404),
            _ => (null, $"'{database}' matches several databases; pass one of: {string.Join(", ", matches.Select(m => m.Name))}.", 409)
        };
    }

    static (DatabaseTarget?, string?, int) Existing(string name, string fullPath, string? password)
        => File.Exists(fullPath)
            ? (new DatabaseTarget(name, fullPath, password), null, 200)
            : (null, $"'{name}' does not exist ({fullPath}). The plugin opens existing databases only.", 404);

    DatabaseFile Describe(FileInfo file, string? registeredName, bool registered)
    {
        var owner = AppFolders.Owner(Folders, file.FullName);
        var wal = new FileInfo(file.FullName + "-wal");
        return new DatabaseFile(
            registeredName ?? (owner is null ? file.FullName : Display(owner, file.FullName)),
            owner?.Name,
            owner is null ? null : AppFolders.Relative(owner, file.FullName),
            file.FullName,
            file.Exists,
            file.Exists ? file.Length : null,
            wal.Exists ? wal.Length : null,
            File.Exists(file.FullName + "-journal"),
            file.Exists ? file.LastWriteTimeUtc : null,
            registered);
    }

    static string Display(AppFolder folder, string fullPath) => $"{folder.Name}/{AppFolders.Relative(folder, fullPath)}";

    bool HasDatabaseExtension(FileInfo file)
        => options.Extensions.Any(e => file.Name.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// True for a file starting with the SQLite header, and for an empty file with a database extension:
    /// SQLite writes nothing to a new database until its first table.
    /// </summary>
    bool IsSqlite(FileInfo file)
    {
        try
        {
            if (file.Length == 0)
                return HasDatabaseExtension(file);
            if (file.Length < Header.Length)
                return false;

            Span<byte> start = stackalloc byte[16];
            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false) == start.Length && start.SequenceEqual(Header);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}

/// <summary>A database a tool works on.</summary>
sealed record DatabaseTarget(string Name, string FullPath, string? Password);

/// <summary>A database file, from the <c>databases</c> tool.</summary>
/// <param name="Name">What to pass as <c>database</c> to the other tools.</param>
/// <param name="Folder">The app folder it is in, if any.</param>
/// <param name="Path">Its path inside that folder.</param>
/// <param name="FullPath">Its full path on the device.</param>
/// <param name="Exists">False for a database named in the options that hasn't been created yet.</param>
/// <param name="Size">The main file's size in bytes. Recent writes may still be in the WAL file.</param>
/// <param name="WalSize">The size of the write-ahead log, when the database uses WAL and one exists.</param>
/// <param name="HotJournal">True when a rollback journal exists: a write is in progress, or one was interrupted.</param>
/// <param name="Modified">The main file's last write time, UTC.</param>
/// <param name="Registered">True when the app named it with AddDatabase.</param>
public sealed record DatabaseFile(
    string Name,
    string? Folder,
    string? Path,
    string FullPath,
    bool Exists,
    long? Size,
    long? WalSize,
    bool HotJournal,
    DateTime? Modified,
    bool Registered);
