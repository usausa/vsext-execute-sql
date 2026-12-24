namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record ConfirmEvent(int Id, ConfirmReason Reason, IReadOnlyList<string> Statements, string DataSource, string? Database) : ExecutionEvent;
