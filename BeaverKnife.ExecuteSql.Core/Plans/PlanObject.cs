namespace BeaverKnife.ExecuteSql.Core.Plans;

public sealed record PlanObject
{
    public string? Schema { get; init; }

    public string? Table { get; init; }

    public string? Index { get; init; }

    public string? Alias { get; init; }

    public string FormatName()
    {
        var name = String.Join('.', new[] { Table, Index }.Where(static x => x is not null));
        return (Alias is null) || (Alias == Table) ? name : $"{name} {Alias}";
    }
}
