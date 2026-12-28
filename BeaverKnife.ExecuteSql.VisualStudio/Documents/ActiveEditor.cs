namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using System.Globalization;
using System.Text.Json;

using Microsoft.VisualStudio.Extensibility;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

internal sealed record ActiveEditor(string FilePath, int TextVersion, IReadOnlyList<TextRange> Ranges, string? SelectedPath)
{
    private const string Extension = ".sql";

    private const string ContextKey = "Editor.EditorContext";

    public bool IsSql => HasExtension(FilePath);

    public bool IsSelected => !HasExtension(SelectedPath) || String.Equals(SelectedPath, FilePath, StringComparison.OrdinalIgnoreCase);

    public bool HasSelection => (Ranges is not [var range]) || (range.StartLine != range.EndLine) || (range.StartColumn != range.EndColumn);

    public static ActiveEditor? Find(IClientContext context) =>
        context.TryGetValue(ContextKey, out var value) && (value is not null)
            ? Parse(value, context.TryGetValue(ClientContextKey.Shell.ActiveSelectionPath, out var selection) ? selection : null)
            : null;

    internal static ActiveEditor? Parse(string value, string? selection)
    {
        using var context = JsonDocument.Parse(value);
        if (context.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var id = context.RootElement.GetProperty("ActiveTextViewId").GetInt32();
        if (!context.RootElement.GetProperty("TextViews").TryGetProperty(id.ToString(CultureInfo.InvariantCulture), out var view))
        {
            return null;
        }

        var document = view.GetProperty("Document");
        if (GetFilePath(document.GetProperty("Uri").GetString()) is not { } path)
        {
            return null;
        }

        var ranges = view.GetProperty("Selections").EnumerateArray().Select(GetRange).ToList();
        var selectedPath = selection is null ? null : JsonSerializer.Deserialize<string>(selection);
        return new ActiveEditor(path, document.GetProperty("Version").GetInt32(), ranges, selectedPath);
    }

    private static string? GetFilePath(string? value)
    {
        if (Path.IsPathFullyQualified(value ?? string.Empty))
        {
            return value;
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.IsFile ? uri.LocalPath : null;
    }

    private static bool HasExtension(string? path) =>
        path?.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ?? false;

    private static TextRange GetRange(JsonElement selection)
    {
        var active = GetPosition(selection.GetProperty("ActivePoint"));
        var anchor = GetPosition(selection.GetProperty("AnchorPoint"));
        var (start, end) = active.CompareTo(anchor) < 0 ? (active, anchor) : (anchor, active);
        return new TextRange(start.Line, start.Column, end.Line, end.Column);
    }

    private static (int Line, int Column) GetPosition(JsonElement point) =>
        (point.GetProperty("Line").GetInt32(), point.GetProperty("Column").GetInt32());
}
