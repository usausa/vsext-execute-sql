namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record AffectedEvent(long Rows, string? Statement) : ExecutionEvent;
