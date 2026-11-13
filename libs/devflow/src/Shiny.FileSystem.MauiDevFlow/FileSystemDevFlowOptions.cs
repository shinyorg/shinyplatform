namespace Shiny.FileSystem.MauiDevFlow;

/// <summary>Options for the file system DevFlow plugin.</summary>
public sealed class FileSystemDevFlowOptions
{
    internal Dictionary<string, string?> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds a folder the tools can browse, or replaces a default one: <c>appData</c>, <c>cache</c>,
    /// <c>documents</c> or <c>temp</c>. The defaults come from .NET MAUI's <c>FileSystem</c> when the app
    /// has it, and the platform's conventions otherwise.
    /// </summary>
    public FileSystemDevFlowOptions AddFolder(string name, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Folders[name] = path;
        return this;
    }

    /// <summary>Hides a default folder from the tools.</summary>
    public FileSystemDevFlowOptions RemoveFolder(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Folders[name] = null;
        return this;
    }

    /// <summary>Only map the tools that read. Off by default.</summary>
    public bool ReadOnly { get; set; }

    /// <summary>How many bytes the <c>read</c> tool returns when the caller does not say.</summary>
    public int DefaultReadBytes { get; set; } = 256 * 1024;

    /// <summary>The most bytes one <c>read</c> returns, and the largest content one <c>write</c> accepts.</summary>
    public int MaxReadBytes { get; set; } = 8 * 1024 * 1024;

    /// <summary>The most entries <c>list</c> and <c>find</c> return, whatever the caller asks for.</summary>
    public int MaxEntries { get; set; } = 5000;
}
