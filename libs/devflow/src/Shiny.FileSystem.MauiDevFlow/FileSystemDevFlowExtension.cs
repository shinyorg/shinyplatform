using System.Text;
using System.Text.Unicode;
using Microsoft.Maui.DevFlow.Extensibility;
using Shiny.MauiDevFlow;

namespace Shiny.FileSystem.MauiDevFlow;

/// <summary>
/// DevFlow plugin for the app's own storage. Registered by
/// <see cref="FileSystemDevFlowServiceCollectionExtensions.AddShinyFileSystemDevFlow"/>.
/// </summary>
public sealed class FileSystemDevFlowExtension(FileSystemDevFlowOptions options)
    : DevFlowExtension(
        ExtensionNamespace,
        "App storage: browse, search, read, write, move and delete files in the app's data, cache, documents and temp folders.")
{
    /// <summary>The DevFlow namespace the plugin is served under.</summary>
    public const string ExtensionNamespace = "org.shiny.files";

    const string Category = "files";

    const string LocationParameters = """
        "folder": { "type": "string", "description": "A folder name from the folders tool, e.g. appData, cache, documents or temp. Defaults to appData. Ignored when path is absolute." },
        "path": { "type": "string", "description": "Path inside the folder, with forward slashes, e.g. 'logs/today.txt'. An absolute path is accepted when it is inside one of the folders." }
        """;

    const string DestinationParameters = """
        "toFolder": { "type": "string", "description": "The destination folder. Defaults to the source's folder." },
        "to": { "type": "string", "description": "Destination path inside toFolder, or an absolute path inside one of the folders." },
        "overwrite": { "type": "boolean", "description": "Replace a file already at the destination. Directories are never merged." }
        """;

    // Resolved on first use: .NET MAUI's FileSystem is not ready while the app's services are being built.
    readonly Lazy<IReadOnlyList<AppFolder>> folders = new(() => AppFolders.Resolve(options.Folders));

    /// <summary>Tools are published to MCP as <c>ext_files_*</c>.</summary>
    public override string? ToolPrefix => "files";

    internal IReadOnlyList<AppFolder> Folders => folders.Value;

    /// <inheritdoc />
    protected override void Configure(IDevFlowExtensionBuilder builder)
    {
        builder.MapTool(
            "folders",
            "The app's storage folders the other tools work in (appData, cache, documents, temp and any the app added), with their full paths, where each path came from, and whether it exists yet. Also whether the plugin is read-only. Call this first.",
            "GET",
            "/folders",
            Tool.Sync(_ => new FoldersResult(
                Folders.Select(f => new FolderInfo(f.Name, f.Path, f.Source, Directory.Exists(f.Path))).ToList(),
                options.ReadOnly)),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "list",
            "Lists a directory: name, path, type, size and last write time of each entry, directories first. Set recursive to walk subdirectories (symbolic links to directories are not followed) and pattern to keep only matching names. Results stop at limit; 'truncated' says when they did.",
            "GET",
            "/list",
            Guard(List),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}},
                    "pattern": { "type": "string", "description": "A name pattern with * and ?, e.g. '*.json'. Matching ignores case." },
                    "recursive": { "type": "boolean", "description": "Include subdirectories' contents." },
                    "maxDepth": { "type": "integer", "description": "How many levels below the directory to walk when recursive. Default 10." },
                    "limit": { "type": "integer", "description": "The most entries to return. Default 500." }
                  }
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "find",
            "Finds files and directories whose names match a pattern, in one folder or all of them, e.g. '*.db' or 'settings*'. Returns the same entries as list.",
            "GET",
            "/find",
            Guard(Find),
            parameters: Tool.Schema("""
                {
                  "type": "object",
                  "properties": {
                    "pattern": { "type": "string", "description": "A name pattern with * and ?. Matching ignores case." },
                    "folder": { "type": "string", "description": "Search only this folder. Omit to search them all." },
                    "limit": { "type": "integer", "description": "The most entries to return. Default 500." }
                  },
                  "required": ["pattern"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "info",
            "Details of one file or directory: size, creation and last write times, attributes and link target, and for a directory the number of files and directories below it and their total size.",
            "GET",
            "/info",
            Guard(Info),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}}
                  },
                  "required": ["path"]
                }
                """),
            annotations: Tool.Read(Category));

        builder.MapTool(
            "read",
            "Reads a file, or a range of it. With encoding 'auto' (the default) UTF-8 text comes back as text and anything else as base64. For a large file, read it in pieces: pass the previous result's offset + length as the next offset until 'truncated' is false. The file is opened so the app can keep reading and writing it.",
            "GET",
            "/read",
            Guard(Read),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}},
                    "encoding": { "type": "string", "enum": ["auto", "text", "base64"], "description": "How to return the bytes. 'text' decodes as UTF-8 whatever the content." },
                    "offset": { "type": "integer", "description": "Byte offset to start at. Default 0." },
                    "length": { "type": "integer", "description": "The most bytes to read. Default 256 KiB." }
                  },
                  "required": ["path"]
                }
                """),
            annotations: Tool.Read(Category));

        if (options.ReadOnly)
            return;

        builder.MapTool(
            "write",
            "Writes a file, creating it and any missing directories. The content replaces the file in one step, so the app never reads a half-written file, unless append is set. Changes the app's data.",
            "POST",
            "/write",
            Guard(Write),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}},
                    "content": { "type": "string", "description": "The file's content: text, or base64 when encoding is 'base64'." },
                    "encoding": { "type": "string", "enum": ["text", "base64"], "description": "How content is encoded. Text is written as UTF-8 without a byte order mark. Default text." },
                    "append": { "type": "boolean", "description": "Add to the end of the file instead of replacing it." },
                    "overwrite": { "type": "boolean", "description": "Replace an existing file. Default true." }
                  },
                  "required": ["path", "content"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "mkdir",
            "Creates a directory and any missing parents. Does nothing if it already exists.",
            "POST",
            "/mkdir",
            Guard(MakeDirectory),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}}
                  },
                  "required": ["path"]
                }
                """),
            annotations: new DevFlowToolAnnotations { Idempotent = true, Category = Category });

        builder.MapTool(
            "delete",
            "Deletes a file or directory. A directory that isn't empty needs recursive. A folder itself can't be deleted. Changes the app's data and can't be undone.",
            "POST",
            "/delete",
            Guard(Delete),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}},
                    "recursive": { "type": "boolean", "description": "Delete a directory with everything in it." }
                  },
                  "required": ["path"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "move",
            "Moves or renames a file or directory, within a folder or between folders. Changes the app's data.",
            "POST",
            "/move",
            Guard(request => Transfer(request, move: true)),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}},
                    {{DestinationParameters}}
                  },
                  "required": ["path", "to"]
                }
                """),
            annotations: Tool.Destructive(Category));

        builder.MapTool(
            "copy",
            "Copies a file, or a directory with everything in it, within a folder or between folders.",
            "POST",
            "/copy",
            Guard(request => Transfer(request, move: false)),
            parameters: Tool.Schema($$"""
                {
                  "type": "object",
                  "properties": {
                    {{LocationParameters}},
                    {{DestinationParameters}}
                  },
                  "required": ["path", "to"]
                }
                """),
            annotations: Tool.Destructive(Category));
    }

    DevFlowResponse List(DevFlowRequest request)
    {
        var (target, error) = Locate(request, "folder", "path");
        if (target is null)
            return error!;
        if (!Directory.Exists(target.FullPath))
            return File.Exists(target.FullPath)
                ? DevFlowResponse.Error($"'{target.Display}' is a file; use info or read.", 409)
                : NotFound(target);

        var recursive = request.GetBool("recursive");
        var enumeration = Enumeration(recursive, Math.Clamp(request.GetInt("maxDepth", 10), 0, 64));
        var limit = Limit(request);
        var entries = new DirectoryInfo(target.FullPath)
            .EnumerateFileSystemInfos(request.GetString("pattern") ?? "*", enumeration)
            .Take(limit + 1)
            .Select(i => ToEntry(target.Folder, i))
            .ToList();

        var truncated = entries.Count > limit;
        if (truncated)
            entries.RemoveAt(entries.Count - 1);
        entries = Sort(entries);
        return DevFlowResponse.Json(new ListResult(
            target.Folder.Name,
            target.RelativePath,
            target.FullPath,
            entries,
            entries.Count(e => e.Type == "file"),
            entries.Count(e => e.Type == "directory"),
            entries.Sum(e => e.Size ?? 0),
            truncated));
    }

    DevFlowResponse Find(DevFlowRequest request)
    {
        var pattern = request.GetString("pattern");
        if (pattern is null)
            return DevFlowResponse.Error("Pass a name pattern in 'pattern', e.g. '*.db'.");

        IEnumerable<AppFolder> searched = Folders;
        if (request.GetString("folder") is { } name)
        {
            if (FindFolder(name) is not { } folder)
                return UnknownFolder(name);
            searched = [folder];
        }

        var limit = Limit(request);
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var entries = searched
            .Where(f => Directory.Exists(f.Path))
            .SelectMany(f => new DirectoryInfo(f.Path)
                .EnumerateFileSystemInfos(pattern, Enumeration(true, 32))
                .Select(info => (Folder: f, Info: info)))
            // A folder can sit inside another (temp inside cache on some platforms); list each entry once,
            // under the most specific folder.
            .Where(x => seen.Add(x.Info.FullName))
            .Take(limit + 1)
            .Select(x => ToEntry(AppFolders.Owner(Folders, x.Info.FullName) ?? x.Folder, x.Info))
            .ToList();

        var truncated = entries.Count > limit;
        if (truncated)
            entries.RemoveAt(entries.Count - 1);
        return DevFlowResponse.Json(new FindResult(pattern, Sort(entries), truncated));
    }

    DevFlowResponse Info(DevFlowRequest request)
    {
        var (target, error) = Locate(request, "folder", "path");
        if (target is null)
            return error!;

        FileSystemInfo info = Directory.Exists(target.FullPath) ? new DirectoryInfo(target.FullPath) : new FileInfo(target.FullPath);
        if (!info.Exists)
            return NotFound(target);

        int? files = null, directories = null;
        long? totalBytes = null;
        var countTruncated = false;
        if (info is DirectoryInfo directory)
        {
            const int maxCounted = 100_000;
            files = 0;
            directories = 0;
            totalBytes = 0;
            var counted = 0;
            foreach (var child in directory.EnumerateFileSystemInfos("*", Enumeration(true, 64)))
            {
                if (++counted > maxCounted)
                {
                    countTruncated = true;
                    break;
                }
                if (child is FileInfo file)
                {
                    files++;
                    totalBytes += file.Length;
                }
                else
                {
                    directories++;
                }
            }
        }

        return DevFlowResponse.Json(new FileDetails(
            ToEntry(target.Folder, info),
            info.CreationTimeUtc,
            info.Attributes.ToString(),
            files,
            directories,
            totalBytes,
            countTruncated));
    }

    DevFlowResponse Read(DevFlowRequest request)
    {
        var (target, error) = Locate(request, "folder", "path");
        if (target is null)
            return error!;
        if (Directory.Exists(target.FullPath))
            return DevFlowResponse.Error($"'{target.Display}' is a directory; use list.", 409);
        if (!File.Exists(target.FullPath))
            return NotFound(target);

        var encoding = request.GetString("encoding")?.ToLowerInvariant() ?? "auto";
        if (encoding is not ("auto" or "text" or "base64"))
            return DevFlowResponse.Error("encoding must be auto, text or base64.");

        var offset = Math.Max(0L, long.TryParse(request.GetParameter("offset"), out var o) ? o : 0);
        var length = Math.Clamp(request.GetInt("length", options.DefaultReadBytes), 0, options.MaxReadBytes);

        // Shared so the app can keep writing the file, or delete it, while it is read.
        using var stream = new FileStream(target.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var size = stream.Length;
        var buffer = new byte[(int)Math.Min(length, Math.Max(0, size - offset))];
        var read = 0;
        if (buffer.Length > 0)
        {
            stream.Position = offset;
            read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        }

        var bytes = buffer.AsSpan(0, read);
        var truncated = offset + read < size;
        if (encoding != "base64" && truncated)
            bytes = bytes[..CompleteUtf8Length(bytes)];

        if (encoding == "auto")
            encoding = bytes.IndexOf((byte)0) < 0 && Utf8.IsValid(bytes) ? "text" : "base64";

        var content = encoding == "text" ? Encoding.UTF8.GetString(bytes) : Convert.ToBase64String(bytes);
        return DevFlowResponse.Json(new ReadResult(
            target.Folder.Name,
            target.RelativePath,
            size,
            offset,
            bytes.Length,
            encoding,
            content,
            offset + bytes.Length < size));
    }

    DevFlowResponse Write(DevFlowRequest request)
    {
        var (target, error) = Locate(request, "folder", "path");
        if (target is null)
            return error!;
        if (target.IsFolderRoot || Directory.Exists(target.FullPath))
            return DevFlowResponse.Error($"'{target.Display}' is a directory.", 409);

        var content = request.GetParameter("content");
        if (content is null)
            return DevFlowResponse.Error("Pass the file's content in 'content'.");

        byte[] bytes;
        switch (request.GetString("encoding")?.ToLowerInvariant() ?? "text")
        {
            case "text":
                bytes = new UTF8Encoding(false).GetBytes(content);
                break;
            case "base64":
                try
                {
                    bytes = Convert.FromBase64String(content);
                }
                catch (FormatException)
                {
                    return DevFlowResponse.Error("content is not valid base64.");
                }
                break;
            default:
                return DevFlowResponse.Error("encoding must be text or base64.");
        }
        if (bytes.Length > options.MaxReadBytes)
            return DevFlowResponse.Error($"The content is {bytes.Length} bytes; the most one write accepts is {options.MaxReadBytes}.", 413);

        var append = request.GetBool("append");
        var exists = File.Exists(target.FullPath);
        if (exists && !append && !request.GetBool("overwrite", true))
            return DevFlowResponse.Error($"'{target.Display}' already exists. Pass overwrite=true to replace it.", 409);

        Directory.CreateDirectory(Path.GetDirectoryName(target.FullPath)!);
        if (append)
        {
            using var stream = new FileStream(target.FullPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            stream.Write(bytes);
        }
        else
        {
            // Written beside the file and moved over it, so a reader sees the old content or the new, never part.
            var staging = Path.Combine(Path.GetDirectoryName(target.FullPath)!, $".{Path.GetFileName(target.FullPath)}.{Guid.NewGuid():N}.devflow");
            try
            {
                File.WriteAllBytes(staging, bytes);
                File.Move(staging, target.FullPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(staging))
                    File.Delete(staging);
            }
        }

        return DevFlowResponse.Json(new WriteResult(ToEntry(target.Folder, new FileInfo(target.FullPath)), bytes.Length, exists && !append, append));
    }

    DevFlowResponse MakeDirectory(DevFlowRequest request)
    {
        var (target, error) = Locate(request, "folder", "path");
        if (target is null)
            return error!;
        if (File.Exists(target.FullPath))
            return DevFlowResponse.Error($"'{target.Display}' is a file.", 409);

        return DevFlowResponse.Json(ToEntry(target.Folder, Directory.CreateDirectory(target.FullPath)));
    }

    DevFlowResponse Delete(DevFlowRequest request)
    {
        var (target, error) = Locate(request, "folder", "path");
        if (target is null)
            return error!;
        if (target.IsFolderRoot)
            return DevFlowResponse.Error($"'{target.Folder.Name}' is one of the app's folders and can't be deleted. Delete what's in it instead.", 403);

        if (File.Exists(target.FullPath))
        {
            File.Delete(target.FullPath);
            return DevFlowResponse.Ok($"Deleted file {target.Display}");
        }
        if (!Directory.Exists(target.FullPath))
            return NotFound(target);

        var recursive = request.GetBool("recursive");
        if (!recursive && Directory.EnumerateFileSystemEntries(target.FullPath).Any())
            return DevFlowResponse.Error($"'{target.Display}' is not empty. Pass recursive=true to delete it with everything in it.", 409);

        Directory.Delete(target.FullPath, recursive);
        return DevFlowResponse.Ok($"Deleted directory {target.Display}");
    }

    DevFlowResponse Transfer(DevFlowRequest request, bool move)
    {
        var (source, error) = Locate(request, "folder", "path");
        if (source is null)
            return error!;
        if (request.GetString("to") is null)
            return DevFlowResponse.Error("Pass the destination path in 'to'.");
        var (destination, destinationError) = Locate(request, "toFolder", "to", source.Folder);
        if (destination is null)
            return destinationError!;

        if (source.IsFolderRoot && move)
            return DevFlowResponse.Error($"'{source.Folder.Name}' is one of the app's folders and can't be moved.", 403);
        if (destination.IsFolderRoot)
            return DevFlowResponse.Error("Name the destination itself, not just a folder: e.g. to='backup/app.db'.", 400);
        if (AppFolders.PathEquals(source.FullPath, destination.FullPath))
            return DevFlowResponse.Error("The source and destination are the same.", 400);

        var overwrite = request.GetBool("overwrite");
        if (Directory.Exists(destination.FullPath))
            return DevFlowResponse.Error($"'{destination.Display}' is an existing directory; directories are never merged or replaced.", 409);
        if (File.Exists(destination.FullPath) && !overwrite)
            return DevFlowResponse.Error($"'{destination.Display}' already exists. Pass overwrite=true to replace it.", 409);

        Directory.CreateDirectory(Path.GetDirectoryName(destination.FullPath)!);
        if (File.Exists(source.FullPath))
        {
            if (move)
                File.Move(source.FullPath, destination.FullPath, overwrite);
            else
                File.Copy(source.FullPath, destination.FullPath, overwrite);
            return DevFlowResponse.Json(ToEntry(destination.Folder, new FileInfo(destination.FullPath)));
        }

        if (!Directory.Exists(source.FullPath))
            return NotFound(source);
        if (AppFolders.IsWithin(source.FullPath, destination.FullPath))
            return DevFlowResponse.Error("A directory can't be moved or copied into itself.", 400);
        if (File.Exists(destination.FullPath))
            return DevFlowResponse.Error($"'{destination.Display}' is a file; a directory can't replace it.", 409);

        if (move)
            Directory.Move(source.FullPath, destination.FullPath);
        else
            CopyDirectory(source.FullPath, destination.FullPath);
        return DevFlowResponse.Json(ToEntry(destination.Folder, new DirectoryInfo(destination.FullPath)));
    }

    static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        // A link to a directory is skipped rather than followed out of the tree.
        foreach (var directory in new DirectoryInfo(source).EnumerateDirectories().Where(d => d.LinkTarget is null))
            CopyDirectory(directory.FullName, Path.Combine(destination, directory.Name));
    }

    /// <summary>The path a request names, kept inside one of the folders.</summary>
    (Target? Target, DevFlowResponse? Error) Locate(DevFlowRequest request, string folderParameter, string pathParameter, AppFolder? defaultFolder = null)
    {
        var path = request.GetString(pathParameter);
        var folderName = request.GetString(folderParameter);

        if (path is not null && Path.IsPathFullyQualified(path))
        {
            var full = AppFolders.Normalize(path);
            var owner = AppFolders.Owner(Folders, full);
            if (owner is null)
                return (null, DevFlowResponse.Error(
                    $"'{path}' is outside the app's folders ({string.Join(", ", Folders.Select(f => $"{f.Name}: {f.Path}"))}).",
                    403));
            return (new Target(owner, full), null);
        }

        AppFolder? folder;
        if (folderName is not null)
        {
            folder = FindFolder(folderName);
            if (folder is null)
                return (null, UnknownFolder(folderName));
        }
        else
        {
            folder = defaultFolder ?? FindFolder(AppFolders.AppData) ?? Folders.FirstOrDefault();
            if (folder is null)
                return (null, DevFlowResponse.Error("The plugin has no folders. Add one with AddFolder in AddShinyFileSystemDevFlow.", 409));
        }

        var combined = AppFolders.Combine(folder, path);
        return combined is null
            ? (null, DevFlowResponse.Error($"'{path}' leaves the {folder.Name} folder.", 403))
            : (new Target(folder, combined), null);
    }

    AppFolder? FindFolder(string name) => Folders.FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    DevFlowResponse UnknownFolder(string name)
        => DevFlowResponse.Error($"No folder named '{name}'. Folders: {string.Join(", ", Folders.Select(f => f.Name))}.", 404);

    int Limit(DevFlowRequest request) => Math.Clamp(request.GetInt("limit", 500), 1, options.MaxEntries);

    static DevFlowResponse NotFound(Target target) => DevFlowResponse.NotFound($"'{target.Display}' does not exist.");

    static EnumerationOptions Enumeration(bool recursive, int maxDepth) => new()
    {
        RecurseSubdirectories = recursive,
        MaxRecursionDepth = maxDepth,
        IgnoreInaccessible = true,
        // Hidden and system files are the app's too; show them.
        AttributesToSkip = 0,
        MatchCasing = MatchCasing.CaseInsensitive,
        ReturnSpecialDirectories = false
    };

    static FileEntry ToEntry(AppFolder folder, FileSystemInfo info)
    {
        info.Refresh();
        return new FileEntry(
            info.Name,
            folder.Name,
            AppFolders.Relative(folder, info.FullName),
            info.FullName,
            info is DirectoryInfo ? "directory" : "file",
            info is FileInfo { Exists: true } file ? file.Length : null,
            info.LastWriteTimeUtc,
            info.LinkTarget);
    }

    static List<FileEntry> Sort(List<FileEntry> entries)
        => entries
            .OrderBy(e => e.Type == "directory" ? 0 : 1)
            .ThenBy(e => e.Folder, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>The length of <paramref name="bytes"/> without a UTF-8 sequence the end of the buffer cut short.</summary>
    internal static int CompleteUtf8Length(ReadOnlySpan<byte> bytes)
    {
        // Walk back over continuation bytes (10xxxxxx) to the byte that starts the last sequence.
        var max = Math.Min(4, bytes.Length);
        var back = 1;
        while (back <= max && (bytes[^back] & 0xC0) == 0x80)
            back++;
        if (back > max || bytes[^back] < 0x80)
            return bytes.Length;

        var lead = bytes[^back];
        var needed = lead >= 0xF0 ? 4 : lead >= 0xE0 ? 3 : 2;
        return needed > back ? bytes.Length - back : bytes.Length;
    }

    /// <summary>Turns file system failures into error responses instead of 500s.</summary>
    static Func<DevFlowRequest, Task<DevFlowResponse>> Guard(Func<DevFlowRequest, DevFlowResponse> handler)
        => request =>
        {
            try
            {
                return Task.FromResult(handler(request));
            }
            catch (UnauthorizedAccessException ex)
            {
                return Task.FromResult(DevFlowResponse.Error(ex.Message, 403, nameof(UnauthorizedAccessException)));
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
            {
                return Task.FromResult(DevFlowResponse.Error(ex.Message, 409, ex.GetType().Name));
            }
        };

    sealed record Target(AppFolder Folder, string FullPath)
    {
        public string RelativePath => AppFolders.Relative(Folder, FullPath);
        public bool IsFolderRoot => AppFolders.PathEquals(Folder.Path, FullPath);
        public string Display => RelativePath.Length == 0 ? Folder.Name : $"{Folder.Name}/{RelativePath}";
    }
}

/// <summary>Result of the <c>folders</c> tool.</summary>
public sealed record FoldersResult(IReadOnlyList<FolderInfo> Folders, bool ReadOnly);

/// <summary>One of the app's storage folders.</summary>
/// <param name="Name">The name the other tools take.</param>
/// <param name="Path">The full path.</param>
/// <param name="Source"><c>maui</c> (.NET MAUI's FileSystem), <c>platform</c> (the platform's convention) or <c>app</c> (set in the plugin's options).</param>
/// <param name="Exists">False until the app or a tool creates it.</param>
public sealed record FolderInfo(string Name, string Path, string Source, bool Exists);

/// <summary>A file or directory.</summary>
/// <param name="Name">The file or directory name.</param>
/// <param name="Folder">The app folder it is in.</param>
/// <param name="Path">Its path inside the folder, with forward slashes. Pass it back with <paramref name="Folder"/> to the other tools.</param>
/// <param name="FullPath">Its full path on the device.</param>
/// <param name="Type"><c>file</c> or <c>directory</c>.</param>
/// <param name="Size">A file's size in bytes.</param>
/// <param name="Modified">Last write time, UTC.</param>
/// <param name="LinkTarget">Where a symbolic link points.</param>
public sealed record FileEntry(string Name, string Folder, string Path, string FullPath, string Type, long? Size, DateTime Modified, string? LinkTarget);

/// <summary>Result of the <c>list</c> tool. The totals cover the entries returned.</summary>
public sealed record ListResult(string Folder, string Path, string FullPath, IReadOnlyList<FileEntry> Entries, int Files, int Directories, long TotalBytes, bool Truncated);

/// <summary>Result of the <c>find</c> tool.</summary>
public sealed record FindResult(string Pattern, IReadOnlyList<FileEntry> Entries, bool Truncated);

/// <summary>Result of the <c>info</c> tool. The counts are set for a directory and cover everything below it.</summary>
public sealed record FileDetails(FileEntry Entry, DateTime Created, string Attributes, int? Files, int? Directories, long? TotalBytes, bool CountTruncated);

/// <summary>Result of the <c>read</c> tool.</summary>
/// <param name="Folder">The app folder.</param>
/// <param name="Path">The path inside the folder.</param>
/// <param name="Size">The file's whole size in bytes.</param>
/// <param name="Offset">Where the read started.</param>
/// <param name="Length">How many bytes <paramref name="Content"/> holds.</param>
/// <param name="Encoding"><c>text</c> or <c>base64</c>.</param>
/// <param name="Content">The bytes read.</param>
/// <param name="Truncated">True when the file continues past this read; read again from <paramref name="Offset"/> + <paramref name="Length"/>.</param>
public sealed record ReadResult(string Folder, string Path, long Size, long Offset, int Length, string Encoding, string Content, bool Truncated);

/// <summary>Result of the <c>write</c> tool.</summary>
public sealed record WriteResult(FileEntry Entry, int BytesWritten, bool Replaced, bool Appended);
