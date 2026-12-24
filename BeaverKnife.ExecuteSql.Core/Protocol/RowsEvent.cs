namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record RowsEvent(int Index, IReadOnlyList<string?[]> Rows) : ExecutionEvent
{
    public IReadOnlyList<CutCell> Cut { get; init; } = [];
}
