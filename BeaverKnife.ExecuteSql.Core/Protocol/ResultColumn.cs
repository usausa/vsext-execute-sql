namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record ResultColumn(string Name, string Type, ColumnKind Kind, bool? Nullable);
