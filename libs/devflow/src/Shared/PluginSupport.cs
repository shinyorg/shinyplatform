using System.Text.Json;
using Microsoft.Maui.DevFlow.Extensibility;

namespace Shiny.MauiDevFlow;

// Compiled into every plugin package (see Directory.Build.props), so the packages share no runtime
// dependency beyond Microsoft.Maui.DevFlow.Extensibility.

/// <summary>Helpers for declaring tools.</summary>
static class Tool
{
    /// <summary>Parses a JSON schema written inline.</summary>
    public static JsonElement Schema(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    /// <summary>A tool that only reads state.</summary>
    public static DevFlowToolAnnotations Read(string category) => new() { ReadOnly = true, Idempotent = true, Category = category };

    /// <summary>A tool that only affects the plugin's own buffers.</summary>
    public static DevFlowToolAnnotations Housekeeping(string category) => new() { Idempotent = true, Category = category };

    /// <summary>A tool that changes the app's state.</summary>
    public static DevFlowToolAnnotations Destructive(string category) => new() { Destructive = true, Category = category };

    /// <summary>Wraps a synchronous handler.</summary>
    public static Func<DevFlowRequest, Task<DevFlowResponse>> Sync(Func<DevFlowRequest, object?> handler)
        => request => Task.FromResult(DevFlowResponse.Json(handler(request)));
}

/// <summary>Typed reads of tool parameters, which arrive as query values for GET and in the body otherwise.</summary>
static class ToolParameters
{
    public static bool GetBool(this DevFlowRequest request, string name, bool defaultValue = false)
        => bool.TryParse(request.GetParameter(name), out var value) ? value : defaultValue;

    public static int GetInt(this DevFlowRequest request, string name, int defaultValue)
        => int.TryParse(request.GetParameter(name), out var value) ? value : defaultValue;

    public static string? GetString(this DevFlowRequest request, string name)
        => request.GetParameter(name) is { Length: > 0 } value ? value : null;

    /// <summary>True when <paramref name="value"/> contains <paramref name="filter"/>, ignoring case. A null filter matches.</summary>
    public static bool Matches(this string? value, string? filter)
        => filter is null || (value?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false);
}

/// <summary>Turns objects into readable, size-limited values for events.</summary>
static class Describe
{
    /// <summary>The type name as a developer writes it: <c>List&lt;Order&gt;</c> rather than <c>List`1</c>.</summary>
    public static string TypeName(Type type)
    {
        if (!type.IsGenericType)
            return type.Name;

        var name = type.Name;
        var tick = name.IndexOf('`');
        if (tick > 0)
            name = name[..tick];
        return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(TypeName))}>";
    }

    /// <summary>
    /// Serializes <paramref name="value"/> for display, cut to <paramref name="maxLength"/> characters.
    /// Never throws: a value that cannot be serialized is shown by its type.
    /// </summary>
    public static string? Json(object? value, int maxLength = 2048)
    {
        if (value is null)
            return null;

        string json;
        try
        {
            json = DevFlowJson.Serialize(value);
        }
        catch (Exception ex)
        {
            return $"<{TypeName(value.GetType())}: {ex.GetType().Name}>";
        }
        return json.Length <= maxLength ? json : json[..maxLength] + "…";
    }

    /// <summary>One line describing an exception.</summary>
    public static string? Error(Exception? exception)
        => exception is null ? null : $"{exception.GetType().Name}: {exception.Message}";

    public static double Milliseconds(TimeSpan elapsed) => Math.Round(elapsed.TotalMilliseconds, 2);
}
