namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Text.Encodings.Web;
using System.Text.Json;

internal static class ProtocolJson
{
    public static readonly JsonWriterOptions WriterOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static T Read<T>(string line, JsonDocumentOptions options, Func<JsonElement, T> read)
    {
        using var document = JsonDocument.Parse(line, options);
        try
        {
            return read(document.RootElement);
        }
        catch (InvalidOperationException ex)
        {
            throw new JsonException(ex.Message, ex);
        }
    }

    public static string ReadString(this JsonElement element, string key) =>
        element.FindString(key) ?? throw CreateMissingKey(key);

    public static string? FindString(this JsonElement element, string key) =>
        element.Find(key, JsonValueKind.String)?.GetString();

    public static int ReadInt32(this JsonElement element, string key) =>
        element.FindInt32(key) ?? throw CreateMissingKey(key);

    public static int? FindInt32(this JsonElement element, string key) =>
        element.Find(key, JsonValueKind.Number) is not { } value ? null : value.TryGetInt32(out var number) ? number : throw CreateInvalidValue(key);

    public static int ReadCount(this JsonElement element, string key)
    {
        var count = element.ReadInt32(key);
        return count >= 0 ? count : throw CreateInvalidValue(key);
    }

    public static long ReadInt64(this JsonElement element, string key) =>
        element.FindInt64(key) ?? throw CreateMissingKey(key);

    public static long? FindInt64(this JsonElement element, string key) =>
        element.Find(key, JsonValueKind.Number) is not { } value ? null : value.TryGetInt64(out var number) ? number : throw CreateInvalidValue(key);

    public static double ReadDouble(this JsonElement element, string key) =>
        element.Find(key, JsonValueKind.Number)?.GetDouble() ?? throw CreateMissingKey(key);

    public static bool ReadBoolean(this JsonElement element, string key) =>
        element.FindBoolean(key) ?? throw CreateMissingKey(key);

    public static bool? FindBoolean(this JsonElement element, string key) =>
        element.Find(key, JsonValueKind.True, JsonValueKind.False)?.GetBoolean();

    public static T ReadName<T>(this JsonElement element, string key, NameTable<T> names)
        where T : struct, Enum =>
        names.Find(element.ReadString(key)) ?? throw CreateInvalidValue(key);

    public static List<T> ReadList<T>(this JsonElement element, string key, Func<JsonElement, T> read) =>
        element.FindList(key, read) ?? throw CreateMissingKey(key);

    public static List<T>? FindList<T>(this JsonElement element, string key, Func<JsonElement, T> read) =>
        element.Find(key, JsonValueKind.Array)?.EnumerateArray().Select(read).ToList();

    private static JsonElement? Find(this JsonElement element, string key, params ReadOnlySpan<JsonValueKind> kinds)
    {
        if (!element.TryGetProperty(key, out var value))
        {
            return null;
        }

        return kinds.Contains(value.ValueKind) ? value : throw CreateInvalidValue(key);
    }

    private static JsonException CreateMissingKey(string key) => new($"Missing key '{key}'.");

    private static JsonException CreateInvalidValue(string key) => new($"Invalid value for '{key}'.");
}
