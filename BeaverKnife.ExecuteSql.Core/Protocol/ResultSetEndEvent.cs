namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record ResultSetEndEvent(int Index, long Rows, long? Total) : ExecutionEvent;
