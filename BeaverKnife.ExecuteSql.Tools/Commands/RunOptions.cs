namespace BeaverKnife.ExecuteSql.Tools.Commands;

internal sealed record RunOptions(string File, string Format)
{
    public string? Connection { get; init; }

    public string? ConnectionString { get; init; }

    public int MaxRows { get; init; }

    public bool ContinueOnError { get; init; }

    public bool IsConfirmed { get; init; }
}
