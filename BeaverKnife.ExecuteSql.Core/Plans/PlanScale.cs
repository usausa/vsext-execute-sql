namespace BeaverKnife.ExecuteSql.Core.Plans;

public sealed class PlanScale
{
    private readonly double total;

    public PlanScale(PlanOperator root)
    {
        var time = root.Enumerate().Sum(static x => x.SelfMs) ?? 0;
        IsTime = time > 0;
        total = IsTime ? time : root.Enumerate().Sum(static x => x.SelfCost) ?? 0;
    }

    public bool IsTime { get; }

    public bool IsEmpty => total <= 0;

    public double? GetPercentage(PlanOperator value) => IsEmpty ? null : (IsTime ? value.SelfMs : value.SelfCost) * 100 / total;
}
