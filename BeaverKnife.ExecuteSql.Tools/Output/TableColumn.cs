namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class TableColumn
{
    private const string NullText = "NULL";

    public TableColumn(ResultColumn column)
    {
        Name = Add(column.Name);
        IsNumber = column.Kind == ColumnKind.Number;
    }

    public string Name { get; }

    public bool IsNumber { get; }

    public int Width { get; private set; }

    public string Add(string? value)
    {
        var text = TableText.Escape(value ?? NullText);
        foreach (var range in text.AsSpan().Split(TableText.LineBreak))
        {
            Width = Math.Max(Width, TextWidth.Measure(text.AsSpan(range)));
        }

        return text;
    }
}
