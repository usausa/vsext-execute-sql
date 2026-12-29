namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Xml.Linq;

internal sealed class SqlServerPlanTime
{
    private const string Elapsed = "ActualElapsedms";

    private const string Coordinator = "0";

    private readonly Dictionary<string, double> threads;

    public SqlServerPlanTime(IReadOnlyCollection<XElement> counters, IEnumerable<SqlServerPlanTime> children, bool isExclusive, bool isExchange)
    {
        var inputs = Total(children.SelectMany(static x => x.threads));
        var isParallel = counters.Any(static x => !IsCoordinator(x));
        threads = Total(counters
            .Where(x => (x.FindText(Elapsed) is not null) && (!isParallel || !IsCoordinator(x) || (x.FindNumber("ActualExecutions") > 0)))
            .Select(static x => KeyValuePair.Create(x.FindText("Thread") ?? Coordinator, x.FindNumber(Elapsed) ?? 0)));
        if (threads.Count == 0)
        {
            threads = inputs;
            return;
        }

        ElapsedMs = threads.Values.Max();
        var isBatch = counters.Any(static x => x.FindText("ActualExecutionMode") == "Batch");
        if (isExclusive || isBatch)
        {
            SelfMs = ElapsedMs;
        }
        else if (isExchange)
        {
            SelfMs = Math.Max(0, ElapsedMs.Value - inputs.Values.DefaultIfEmpty().Max());
        }
        else
        {
            SelfMs = threads.Max(x => Math.Max(0, x.Value - inputs.GetValueOrDefault(x.Key)));
        }

        if (isBatch)
        {
            threads = Total(threads.Concat(inputs));
        }
    }

    public double? ElapsedMs { get; }

    public double? SelfMs { get; }

    public static bool IsCoordinator(XElement counters) => counters.FindText("Thread") == Coordinator;

    private static Dictionary<string, double> Total(IEnumerable<KeyValuePair<string, double>> values) =>
        values.GroupBy(static x => x.Key).ToDictionary(static x => x.Key, static x => x.Sum(static y => y.Value));
}
