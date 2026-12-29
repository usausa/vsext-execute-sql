namespace BeaverKnife.ExecuteSql.Core.Plans;

public sealed record PlanOperator(int Id, PlanKind Kind, string Name)
{
    public string? Detail { get; init; }

    public string? Role { get; init; }

    public PlanObject? Target { get; init; }

    public string? Condition { get; init; }

    public double? EstimatedRows { get; init; }

    public double? ActualRows { get; init; }

    public double? Loops { get; init; }

    public double? Cost { get; init; }

    public double? SelfCost { get; init; }

    public double? ElapsedMs { get; init; }

    public double? SelfMs { get; init; }

    public double? CpuMs { get; init; }

    public double? LogicalReads { get; init; }

    public double? PhysicalReads { get; init; }

    public int? Workers { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];

    public IReadOnlyList<PlanProperty> Properties { get; init; } = [];

    public IReadOnlyList<PlanOperator> Children { get; init; } = [];

    public IEnumerable<PlanOperator> Enumerate() => Children.SelectMany(static x => x.Enumerate()).Prepend(this);
}
