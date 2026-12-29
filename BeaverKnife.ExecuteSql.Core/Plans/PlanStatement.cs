namespace BeaverKnife.ExecuteSql.Core.Plans;

public sealed record PlanStatement(string Text, string Type, PlanOperator Root)
{
    public double? Cost { get; init; }

    public double? ElapsedMs { get; init; }

    public double? CpuMs { get; init; }

    public double? PlanningMs { get; init; }

    public IReadOnlyList<PlanProperty> Properties { get; init; } = [];

    public IReadOnlyList<string> Warnings { get; init; } = [];

    public IReadOnlyList<PlanSuggestion> Suggestions { get; init; } = [];
}
