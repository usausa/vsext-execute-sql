namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record MessageEvent(MessageSeverity Severity, string Text) : ExecutionEvent;
