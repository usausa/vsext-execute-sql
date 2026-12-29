namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Text.Json;

internal static class PostgresPlanElement
{
    public static double? FindNumber(this JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetDouble() : null;

    public static string? FindText(this JsonElement element, string name) => element.TryGetProperty(name, out var value) ? value.FormatText() : null;

    public static string FormatText(this JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.Array => String.Join(", ", value.EnumerateArray().Select(FormatText)),
        _ => value.GetRawText()
    };

    public static IEnumerable<JsonElement> FindAll(this JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.EnumerateArray() : [];
}
