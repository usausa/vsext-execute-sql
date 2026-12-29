namespace BeaverKnife.ExecuteSql.Core.Plans;

public sealed record PlanObject
{
    public string? Schema { get; init; }

    public string? Table { get; init; }

    public string? Index { get; init; }

    public string? Alias { get; init; }
}
