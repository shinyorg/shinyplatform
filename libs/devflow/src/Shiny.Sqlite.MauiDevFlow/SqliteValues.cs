using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace Shiny.Sqlite.MauiDevFlow;

/// <summary>Converts between tool JSON and SQLite values, and reads result sets.</summary>
static class SqliteValues
{
    /// <summary>
    /// A JSON value as a SQLite parameter: strings as TEXT, integers as INTEGER, other numbers as REAL,
    /// booleans as 1 or 0, <c>{"$base64": "…"}</c> as a BLOB, and any other object or array as its JSON text.
    /// </summary>
    public static object ToParameter(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.Number => value.TryGetInt64(out var integer) ? integer : value.GetDouble(),
        JsonValueKind.True => 1L,
        JsonValueKind.False => 0L,
        JsonValueKind.Object when value.TryGetProperty("$base64", out var blob) => Convert.FromBase64String(blob.GetString() ?? string.Empty),
        JsonValueKind.Null or JsonValueKind.Undefined => DBNull.Value,
        _ => value.GetRawText()
    };

    /// <summary>
    /// Binds a tool's <c>parameters</c>: an object binds by name (<c>{"id": 1}</c> fills <c>@id</c>,
    /// <c>$id</c> or <c>:id</c>), an array binds in order to <c>?1</c>, <c>?2</c>….
    /// </summary>
    public static void Bind(SqliteCommand command, JsonElement? parameters)
    {
        switch (parameters)
        {
            case { ValueKind: JsonValueKind.Object } named:
                foreach (var property in named.EnumerateObject())
                    command.Parameters.AddWithValue(property.Name, ToParameter(property.Value));
                break;

            case { ValueKind: JsonValueKind.Array } positional:
                var index = 0;
                foreach (var item in positional.EnumerateArray())
                    command.Parameters.AddWithValue($"?{++index}", ToParameter(item));
                break;
        }
    }

    /// <summary>Parses a parameter that may arrive as JSON text (a GET query value) or as JSON in the body.</summary>
    public static JsonElement? ParseJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        using var doc = JsonDocument.Parse(text);
        return doc.RootElement.Clone();
    }

    /// <summary>
    /// Reads every result set a command produces. Each keeps at most <paramref name="limit"/> rows; the rest
    /// are skipped and the set is marked truncated.
    /// </summary>
    public static List<ResultSet> ReadAll(SqliteDataReader reader, int limit, int maxValueLength, CancellationToken cancellationToken)
    {
        var sets = new List<ResultSet>();
        do
        {
            if (reader.FieldCount > 0)
                sets.Add(Read(reader, limit, maxValueLength, cancellationToken));
        }
        while (reader.NextResult());
        return sets;
    }

    static ResultSet Read(SqliteDataReader reader, int limit, int maxValueLength, CancellationToken cancellationToken)
    {
        var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
        var types = Enumerable.Range(0, reader.FieldCount).Select(i => NullIfEmpty(reader.GetDataTypeName(i))).ToList();
        var rows = new List<object?[]>();
        var cut = false;
        var more = reader.Read();
        while (more && rows.Count < limit)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < row.Length; i++)
                row[i] = ToJson(reader.GetValue(i), maxValueLength, ref cut);
            rows.Add(row);
            more = reader.Read();
        }
        return new ResultSet(columns, types, rows, more, cut);
    }

    /// <summary>A SQLite value as JSON, with long text and blobs cut to <paramref name="maxLength"/>.</summary>
    public static object? ToJson(object? value, int maxLength, ref bool cut)
    {
        switch (value)
        {
            case null or DBNull:
                return null;

            case string text when text.Length > maxLength:
                cut = true;
                return text[..maxLength] + "…";

            case byte[] bytes:
                var truncated = bytes.Length > maxLength;
                cut |= truncated;
                return new BlobValue(Convert.ToBase64String(bytes, 0, Math.Min(bytes.Length, maxLength)), bytes.Length, truncated);

            // JSON has no infinities; SQLite REAL can hold them.
            case double real when !double.IsFinite(real):
                return real.ToString(System.Globalization.CultureInfo.InvariantCulture);

            default:
                return value;
        }
    }

    public static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}

/// <summary>Rows a statement returned.</summary>
/// <param name="Columns">Column names, in order.</param>
/// <param name="Types">Each column's declared type, where SQLite knows it.</param>
/// <param name="Rows">Each row's values, in column order. A BLOB is <c>{"$base64", "length", "truncated"}</c>.</param>
/// <param name="Truncated">True when the statement returned more rows than the limit.</param>
/// <param name="ValuesTruncated">True when some text or blob values were cut.</param>
public sealed record ResultSet(IReadOnlyList<string> Columns, IReadOnlyList<string?> Types, IReadOnlyList<object?[]> Rows, bool Truncated, bool ValuesTruncated);

/// <summary>A BLOB value. Pass <c>{"$base64": "…"}</c> back to write one.</summary>
public sealed record BlobValue(
    [property: JsonPropertyName("$base64")] string Base64,
    [property: JsonPropertyName("length")] int Length,
    [property: JsonPropertyName("truncated")] bool Truncated);
