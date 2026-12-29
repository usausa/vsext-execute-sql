namespace BeaverKnife.ExecuteSql.Tools.MySql;

internal sealed class MySqlPlanNode
{
    public MySqlPlanNode(string line, string operation, string? role)
    {
        Line = line;
        Operation = operation;
        Role = role;
    }

    public string Line { get; }

    public string Operation { get; }

    public string? Role { get; }

    public double? Cost { get; init; }

    public double? EstimatedRows { get; init; }

    public double? ActualRows { get; init; }

    public double? Loops { get; init; }

    public double? ElapsedMs { get; init; }

    public double? SelfMs { get; private set; }

    public bool IsSeparate { get; init; }

    public List<MySqlPlanNode> Children { get; } = [];

    public double? TotalMs => ElapsedMs ?? Sum(static x => x.TotalMs);

    public double? TotalCost => Cost ?? Sum(static x => x.TotalCost);

    public double? SelfCost => Cost is null ? null : Math.Max(0, Cost.Value - (Sum(static x => x.TotalCost) ?? 0));

    public IEnumerable<MySqlPlanNode> Enumerate() => Children.SelectMany(static x => x.Enumerate()).Prepend(this);

    public void InitializeSelfMs()
    {
        SelfMs = ElapsedMs is null ? null : Math.Max(0, ElapsedMs.Value - (Sum(static x => x.TotalMs) ?? 0));
        foreach (var child in Children)
        {
            child.InitializeSelfMs();
        }
    }

    public void Subtract(MySqlPlanNode child) => SelfMs = Math.Max(0, (SelfMs ?? 0) - (child.TotalMs ?? 0));

    private double? Sum(Func<MySqlPlanNode, double?> selector)
    {
        var values = Children.Where(static x => !x.IsSeparate).Select(selector).OfType<double>().ToList();
        return values.Count == 0 ? null : values.Sum();
    }
}
