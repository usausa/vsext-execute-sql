namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Protocol;

[DataContract]
internal sealed class TableColumn
{
    public TableColumn(ResultColumn column)
    {
        Name = column.Name;
        Type = String.IsNullOrEmpty(column.Type) ? null : column.Type;
        IsNumber = column.Kind == ColumnKind.Number;
    }

    [DataMember]
    public string Name { get; }

    [DataMember]
    public string? Type { get; }

    public bool IsNumber { get; }
}
