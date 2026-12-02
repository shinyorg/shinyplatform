# Shiny.FileSystem.MauiDevFlow

A [DevFlow](https://github.com/dotnet/maui-labs) plugin for an app's own storage. While a .NET MAUI app
runs, the `maui devflow` CLI, MCP clients and the DevFlow Inspector can browse, read, write, move and
delete the files in its data, cache, documents and temp folders, on a simulator or a device, with no
`adb`, no simulator container paths and no rebuild.

```csharp
#if DEBUG
builder.Services.AddShinyFileSystemDevFlow();
builder.AddMauiDevFlowAgent();
#endif
```

## Folders

| Folder | iOS / Mac Catalyst | Android | Windows / macOS / Linux |
|---|---|---|---|
| `appData` | `FileSystem.AppDataDirectory` (`Library`) | `FileSystem.AppDataDirectory` (`files`) | `FileSystem.AppDataDirectory` |
| `cache` | `FileSystem.CacheDirectory` (`Library/Caches`) | `FileSystem.CacheDirectory` (`cache`) | `FileSystem.CacheDirectory` |
| `documents` | `Documents`, where sqlite-net and many apps put their databases | | |
| `temp` | `tmp` | | `Path.GetTempPath()` |

The plugin reads .NET MAUI's `FileSystem` when the app has it, so the folders are the ones the app writes
to, and falls back to each platform's convention otherwise (a plain .NET iOS or Android app). The
`folders` tool says where each path came from. Add, replace or hide folders in the options:

```csharp
builder.Services.AddShinyFileSystemDevFlow(o => o
    .AddFolder("downloads", Path.Combine(FileSystem.AppDataDirectory, "downloads"))
    .RemoveFolder("temp"));
```

Every path a tool is given stays inside a folder: `..` and absolute paths elsewhere are refused, and a
folder itself can't be deleted or moved.

## Tools

| Tool | |
|---|---|
| `folders` | The folders, their full paths, where each path came from and whether it exists. Call it first |
| `list` | A directory's entries with size and last write time; `recursive`, `pattern` (`*.json`), `maxDepth`, `limit` |
| `find` | Files and directories matching a name pattern, across every folder or one |
| `info` | One entry's details; for a directory, the files, directories and bytes below it |
| `read` | A file as text or base64 (`encoding` auto/text/base64), in pieces with `offset` and `length` |
| `write` | Writes text or base64, creating directories; replaces the file in one step, or `append`s (changes app state) |
| `mkdir` | Creates a directory and its parents |
| `delete` | Deletes a file, or a directory with `recursive` (changes app state) |
| `move` | Moves or renames, within a folder or between folders (changes app state) |
| `copy` | Copies a file or a directory tree (changes app state) |

```bash
maui devflow extensions call org.shiny.files folders
maui devflow extensions call org.shiny.files list '{"folder":"cache","recursive":true}'
maui devflow extensions call org.shiny.files read '{"path":"logs/today.log"}'
maui devflow extensions call org.shiny.files write '{"path":"settings.json","content":"{\"theme\":\"dark\"}"}'
```

MCP tools: `ext_files_folders`, `ext_files_list`, `ext_files_find`, `ext_files_info`, `ext_files_read`,
`ext_files_write`, `ext_files_mkdir`, `ext_files_delete`, `ext_files_move`, `ext_files_copy`.

## Working alongside the app

- `read` opens files shared for reading, writing and deleting, so the app keeps writing a log or replacing
  a file while it is read. A file being written can change between two pieces of a large read.
- `write` without `append` writes beside the file and moves it over, so the app never reads a half-written
  file. With `append`, the bytes are added to whatever the app has written.
- For a SQLite database, use [Shiny.Sqlite.MauiDevFlow](../Shiny.Sqlite.MauiDevFlow) rather than copying
  or overwriting the file: a database in WAL mode keeps recent writes in its `-wal` file, and replacing the
  file under an open connection corrupts it.

## Options

| Option | Default | |
|---|---|---|
| `AddFolder(name, path)` / `RemoveFolder(name)` | | Add, replace or hide folders |
| `ReadOnly` | `false` | Map only `folders`, `list`, `find`, `info` and `read` |
| `DefaultReadBytes` | 256 KiB | Bytes `read` returns when the caller doesn't say |
| `MaxReadBytes` | 8 MiB | Most bytes one `read` returns or one `write` accepts |
| `MaxEntries` | 5000 | Most entries `list` and `find` return |
