namespace BeaverKnife.ExecuteSql.Tools.Commands;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed record RunOptions(string File, string Format)
{
    public string? Connection { get; init; }

    public string? ConnectionString { get; init; }

    public int MaxRows { get; init; }

    public PlanMode Plan { get; init; }

    public bool ContinueOnError { get; init; }

    public bool IsConfirmed { get; init; }
}
