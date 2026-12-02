using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Shiny.MauiDevFlow;

/// <summary>A named folder of the app's own storage that a plugin may browse.</summary>
/// <param name="Name">The name tools take, e.g. <c>appData</c>.</param>
/// <param name="Path">The folder's full path.</param>
/// <param name="Source">Where the path came from: <c>maui</c>, <c>platform</c> or <c>app</c> (set in the plugin's options).</param>
sealed record AppFolder(string Name, string Path, string Source);

/// <summary>
/// Finds the app's data, cache, documents and temp folders. .NET MAUI's <c>FileSystem</c> is used when the
/// app has it, so the folders match what the app itself writes to; otherwise the platform's conventions are.
/// </summary>
static class AppFolders
{
    public const string AppData = "appData";
    public const string Cache = "cache";
    public const string Documents = "documents";
    public const string Temp = "temp";

    /// <summary>
    /// The default folders, with <paramref name="overrides"/> replacing or adding to them. A folder set to
    /// null or empty in <paramref name="overrides"/> is removed.
    /// </summary>
    public static IReadOnlyList<AppFolder> Resolve(IReadOnlyDictionary<string, string?> overrides)
    {
        var folders = new List<AppFolder>();
        void Add(string name, string? path, string source)
        {
            if (string.IsNullOrWhiteSpace(path))
                return;
            var full = Normalize(path);
            if (folders.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase) || PathEquals(f.Path, full)))
                return;
            folders.Add(new AppFolder(name, full, source));
        }

        foreach (var (name, path) in overrides)
            Add(name, path, "app");

        // A removed folder must not come back as a default.
        bool Removed(string name) => overrides.Any(o => o.Key.Equals(name, StringComparison.OrdinalIgnoreCase));

        var (mauiData, mauiCache) = FromMaui();
        var platform = FromPlatform();
        foreach (var name in new[] { AppData, Cache, Documents, Temp }.Where(n => !Removed(n)))
        {
            var maui = name switch { AppData => mauiData, Cache => mauiCache, _ => null };
            if (maui is not null)
                Add(name, maui, "maui");
            else if (platform.TryGetValue(name, out var path))
                Add(name, path, "platform");
        }
        return folders;
    }

    /// <summary>
    /// Resolves <paramref name="relativePath"/> inside <paramref name="folder"/>. Returns null when the result
    /// would leave the folder.
    /// </summary>
    public static string? Combine(AppFolder folder, string? relativePath)
    {
        var relative = (relativePath ?? string.Empty).Replace('\\', '/').TrimStart('/');
        var full = Normalize(System.IO.Path.Combine(folder.Path, relative));
        return IsWithin(folder.Path, full) ? full : null;
    }

    /// <summary>The folder holding <paramref name="fullPath"/>, preferring the most specific one.</summary>
    public static AppFolder? Owner(IEnumerable<AppFolder> folders, string fullPath)
    {
        var full = Normalize(fullPath);
        return folders
            .Where(f => IsWithin(f.Path, full))
            .OrderByDescending(f => f.Path.Length)
            .FirstOrDefault();
    }

    /// <summary><paramref name="fullPath"/> relative to <paramref name="folder"/>, with forward slashes.</summary>
    public static string Relative(AppFolder folder, string fullPath)
        => System.IO.Path.GetRelativePath(folder.Path, fullPath).Replace('\\', '/') is var relative && relative == "." ? string.Empty : relative;

    public static bool IsWithin(string folder, string fullPath)
    {
        if (PathEquals(folder, fullPath))
            return true;
        var prefix = folder.EndsWith(System.IO.Path.DirectorySeparatorChar) ? folder : folder + System.IO.Path.DirectorySeparatorChar;
        return fullPath.StartsWith(prefix, Comparison);
    }

    public static bool PathEquals(string a, string b) => string.Equals(a, b, Comparison);

    static StringComparison Comparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static string Normalize(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        var root = System.IO.Path.GetPathRoot(full);
        return full.Length > (root?.Length ?? 0) ? full.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar) : full;
    }

    // Read by name so the plugins don't depend on .NET MAUI. FileSystem only touches platform APIs, so this is
    // safe from any thread once the app is running.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, "Microsoft.Maui.Storage.FileSystem", "Microsoft.Maui.Essentials")]
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The type is kept by DynamicDependency; without it the platform folders are used.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The type is kept by DynamicDependency; without it the platform folders are used.")]
    static (string? AppData, string? Cache) FromMaui()
    {
        try
        {
            var type = Type.GetType("Microsoft.Maui.Storage.FileSystem, Microsoft.Maui.Essentials", throwOnError: false);
            if (type is null)
                return (null, null);
            string? Get(string property) => type.GetProperty(property, BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;
            return (Get("AppDataDirectory"), Get("CacheDirectory"));
        }
        catch
        {
            // Essentials throws on hosts it doesn't support; the platform folders are used instead.
            return (null, null);
        }
    }

    static Dictionary<string, string> FromPlatform()
    {
        var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var temp = System.IO.Path.GetTempPath();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (OperatingSystem.IsIOS() || OperatingSystem.IsMacCatalyst() || OperatingSystem.IsTvOS())
        {
            // The app's sandbox: what NSSearchPathForDirectories returns for Library, Caches and Documents.
            folders[AppData] = System.IO.Path.Combine(home, "Library");
            folders[Cache] = System.IO.Path.Combine(home, "Library", "Caches");
            folders[Documents] = System.IO.Path.Combine(home, "Documents");
            folders[Temp] = temp;
        }
        else if (OperatingSystem.IsAndroid())
        {
            // HOME is Context.FilesDir; Context.CacheDir sits next to it.
            var files = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            folders[AppData] = files;
            if (System.IO.Path.GetDirectoryName(files) is { } appRoot)
                folders[Cache] = System.IO.Path.Combine(appRoot, "cache");
        }
        else
        {
            // A desktop app shares these folders with every other app, so use one named after the app.
            var name = Assembly.GetEntryAssembly()?.GetName().Name ?? "app";
            folders[AppData] = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
            folders[Cache] = OperatingSystem.IsMacOS()
                ? System.IO.Path.Combine(home, "Library", "Caches", name)
                : System.IO.Path.Combine(Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is { Length: > 0 } xdg ? xdg : temp, name);
            folders[Temp] = temp;
        }
        return folders;
    }
}
