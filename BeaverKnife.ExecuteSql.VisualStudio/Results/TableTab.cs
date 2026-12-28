namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Text;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class TableTab : ResultTab
{
    private const int MeasuredRows = 100;

    public TableTab(string title, IReadOnlyList<TableColumn> columns, IReadOnlyList<string?[]> rows)
        : base(title)
    {
        Columns = columns;
        Rows = [.. rows.Select(static x => new TableRow(x))];
        var widths = columns.Select((x, i) => ColumnWidth.Calculate(x.Name, rows.Take(MeasuredRows).Select(y => y[i]))).ToArray();
        Layout = new XamlFragment(TableLayout.Create(columns, widths));
    }

    [DataMember]
    public IReadOnlyList<TableColumn> Columns { get; }

    [DataMember]
    public ObservableList<TableRow> Rows { get; }

    [DataMember]
    public override XamlFragment? Layout { get; }

    [DataMember]
    public override bool CanCopy => true;

    public void AddRows(IReadOnlyList<string?[]> rows)
    {
        Change(() => Rows.AddRange(rows.Select(static x => new TableRow(x)).ToArray()));
    }

    public string CreateText()
    {
        using var writer = new StringWriter();
        var table = new DelimitedWriter(writer, '\t');
        table.WriteRow(Columns.Select(static x => x.Name).ToArray());
        Read(() =>
        {
            foreach (var row in Rows)
            {
                table.WriteRow(row.Cells);
            }
        });
        return writer.ToString();
    }
}
