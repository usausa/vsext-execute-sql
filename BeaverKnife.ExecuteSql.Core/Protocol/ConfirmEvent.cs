namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record ConfirmEvent(int Id, ConfirmReason Reason, IReadOnlyList<string> Statements, string DataSource, string? Database) : ExecutionEvent
{
    public string? Text { get; init; }

    public string Target => Statements.Count == 0 ? "SQL" : String.Join(", ", Statements);
}
