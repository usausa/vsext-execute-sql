namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record ResultSetEvent(int Index, IReadOnlyList<ResultColumn> Columns) : ExecutionEvent;
