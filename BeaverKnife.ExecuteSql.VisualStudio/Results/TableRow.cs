namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

[DataContract]
internal sealed class TableRow
{
    public TableRow(string?[] cells)
    {
        Cells = cells;
    }

    [DataMember]
    public string?[] Cells { get; }
}
