namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using Microsoft.VisualStudio.Extensibility;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

internal sealed class FakeClientContext : IClientContext
{
    private readonly Dictionary<string, string> values = [];

    public string this[string category] => values[category];

    public void SetEditor(string path, int version, params IEnumerable<TextRange> ranges)
    {
        var selections = ranges.Select(static x => new
        {
            ActivePoint = new { Line = x.EndLine, Column = x.EndColumn },
            AnchorPoint = new { Line = x.StartLine, Column = x.StartColumn }
        });
        values["Editor.EditorContext"] = JsonSerializer.Serialize(new
        {
            ActiveTextViewId = 0,
            TextViews = new Dictionary<string, object> { ["0"] = new { Document = new { Uri = path, Version = version }, Selections = selections } }
        });
    }

    public void SetSelection(string path)
    {
        values[ClientContextKey.Shell.ActiveSelectionPath] = JsonSerializer.Serialize(path);
    }

    public bool TryGetValue(string category, [MaybeNullWhen(false)] out string value) => values.TryGetValue(category, out value);
}
