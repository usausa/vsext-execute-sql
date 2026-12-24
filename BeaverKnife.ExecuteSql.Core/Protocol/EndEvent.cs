namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record EndEvent(ExecutionStatus Status, double ElapsedMs) : ExecutionEvent;
