namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Tools.Plans;

internal sealed class PostgresPlanNode
{
    private readonly double[] selves;

    private readonly double[] totals;

    public PostgresPlanNode(JsonElement element, double processes)
    {
        Element = element;
        Name = element.FindText("Node Type") ?? string.Empty;
        SubplanName = element.FindText("Subplan Name");
        Loops = element.FindNumber("Actual Loops");
        totals =
        [
            Sum("Actual Total Time") * (Loops ?? 0) / processes,
            Sum("Shared Hit Blocks", "Shared Read Blocks", "Local Hit Blocks", "Local Read Blocks"),
            Sum("Shared Read Blocks", "Local Read Blocks"),
            Sum("Temp Written Blocks")
        ];
        Children = element.FindAll("Plans").Select(x => new PostgresPlanNode(x, CountProcesses(x, processes))).ToList();
        selves = totals.Select((x, i) => Math.Max(0, x - Children.Where(static y => !y.IsInitPlan).Sum(y => y.totals[i]))).ToArray();
    }

    public JsonElement Element { get; }

    public string Name { get; }

    public string? SubplanName { get; }

    public double? Loops { get; }

    public IReadOnlyList<PostgresPlanNode> Children { get; }

    public bool IsInitPlan => Element.FindText("Parent Relationship") == "InitPlan";

    public bool IsGather => Name is "Gather" or "Gather Merge";

    public double? ElapsedMs => Find(totals, 0);

    public double? SelfMs => Find(selves, 0);

    public double? LogicalReads => Find(selves, 1);

    public double? PhysicalReads => Find(selves, 2);

    public double? TemporaryWrites => Find(selves, 3);

    public IEnumerable<PostgresPlanNode> Enumerate() => Children.SelectMany(static x => x.Enumerate()).Prepend(this);

    public void SubtractFrom(IReadOnlyList<PostgresPlanNode> users)
    {
        for (var i = 0; i < totals.Length; i++)
        {
            var sum = users.Sum(x => x.selves[i]);
            var ratio = sum > 0 ? Math.Max(0, 1 - (totals[i] / sum)) : 0;
            foreach (var user in users)
            {
                user.selves[i] *= ratio;
            }
        }
    }

    private double CountProcesses(JsonElement child, double processes) =>
        IsGather ? Math.Max(1, (child.FindNumber("Actual Loops") ?? 0) / Math.Max(1, Loops ?? 0)) : processes;

    private double Sum(params string[] names) => names.Sum(x => Element.FindNumber(x) ?? 0);

    private double? Find(double[] values, int index) => Loops is null ? null : values[index];
}
