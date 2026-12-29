namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;
using System.Xml.Linq;

using BeaverKnife.ExecuteSql.Core.Plans;

internal static class SqlServerPlanOperator
{
    private const string KeyLookup = "Key Lookup";

    private const string RowsRead = "ActualRowsRead";

    private static readonly string[] SkippedElements = ["OutputList", "RunTimeInformation", "Warnings", "DefinedValues", "ScalarOperator"];

    public static PlanOperator Create(XElement element, bool isExclusive) => Create(element, 1, isExclusive).Operator;

    private static (PlanOperator Operator, SqlServerPlanTime Time) Create(XElement element, int depth, bool isExclusive)
    {
        var elements = GetElements(element).ToList();
        var children = elements.Where(static x => x.Is("RelOp")).Select(x => Create(x, depth + 1, isExclusive)).ToList();
        var physical = element.FindText("PhysicalOp") ?? string.Empty;
        var logical = element.FindText("LogicalOp") ?? string.Empty;
        var name = elements.Exists(static x => x.Is("IndexScan") && x.IsTrue("Lookup")) ? KeyLookup : physical;
        var kind = GetKind(name, logical);
        var threads = element.Find("RunTimeInformation")?.FindAll("RunTimeCountersPerThread").ToList() ?? [];
        var time = new SqlServerPlanTime(threads, children.ConvertAll(static x => x.Time), isExclusive, kind == PlanKind.Exchange);
        var cost = element.FindNumber("EstimatedTotalSubtreeCost");
        var value = new PlanOperator((int)(element.FindNumber("NodeId") ?? 0), kind, name)
        {
            Detail = logical == physical ? null : logical,
            Target = elements.Find(static x => x.Is("Object")) is { } target ? CreateTarget(target) : null,
            Condition = SqlServerPlanText.FormatCondition(elements),
            EstimatedRows = element.FindNumber("EstimateRows") * (1 + (element.FindNumber("EstimateRebinds") ?? 0) + (element.FindNumber("EstimateRewinds") ?? 0)),
            ActualRows = Sum(threads, "ActualRows"),
            Loops = Sum(threads, "ActualExecutions"),
            Cost = cost,
            SelfCost = cost is null ? null : Math.Max(0, cost.Value - children.Sum(static x => x.Operator.Cost ?? 0)),
            ElapsedMs = time.ElapsedMs,
            SelfMs = time.SelfMs,
            CpuMs = Sum(threads, "ActualCPUms"),
            LogicalReads = Sum(threads, "ActualLogicalReads"),
            PhysicalReads = Sum(threads, "ActualPhysicalReads"),
            Workers = threads.Count > 1 ? threads.Count(static x => !SqlServerPlanTime.IsCoordinator(x)) : null,
            Warnings = SqlServerPlanText.FormatWarnings(element.Find("Warnings")),
            Properties = CreateProperties(element, threads),
            Children = children.ConvertAll(static x => x.Operator)
        };
        return (value, time);
    }

    private static IEnumerable<XElement> GetElements(XElement element)
    {
        foreach (var child in element.Elements().Where(static x => !SkippedElements.Contains(x.Name.LocalName)))
        {
            yield return child;
            foreach (var x in child.Is("RelOp") ? [] : GetElements(child))
            {
                yield return x;
            }
        }
    }

    private static PlanObject CreateTarget(XElement element) => new()
    {
        Schema = element.FindName("Schema"),
        Table = element.FindName("Table"),
        Index = element.FindName("Index"),
        Alias = element.FindName("Alias")
    };

    private static List<PlanProperty> CreateProperties(XElement element, List<XElement> threads)
    {
        var properties = element.Attributes().Select(static x => new PlanProperty(x.Name.LocalName, x.Value)).ToList();
        if (Sum(threads, RowsRead) is { } value)
        {
            properties.Add(new PlanProperty(RowsRead, value.ToString(CultureInfo.InvariantCulture)));
        }

        return properties;
    }

    private static double? Sum(List<XElement> threads, string name) => threads.Exists(x => x.FindText(name) is not null) ? threads.Sum(x => x.FindNumber(name)) : null;

    private static PlanKind GetKind(string name, string logical) => name switch
    {
        "Table Scan" or "Clustered Index Scan" or "Columnstore Index Scan" or "Remote Scan" or "Inserted Scan" or "Deleted Scan" or "Parameter Table Scan" or "Log Row Scan" => PlanKind.TableScan,
        "Index Scan" or "Remote Index Scan" => PlanKind.IndexScan,
        "Index Seek" or "Clustered Index Seek" or "Remote Index Seek" => PlanKind.IndexSeek,
        KeyLookup or "RID Lookup" => PlanKind.Lookup,
        "Hash Match" when logical is "Aggregate" or "Partial Aggregate" or "Flow Distinct" => PlanKind.Aggregate,
        "Hash Match" when logical == "Union" => PlanKind.Union,
        "Nested Loops" or "Hash Match" or "Merge Join" or "Adaptive Join" => PlanKind.Join,
        "Stream Aggregate" or "Window Aggregate" or "Segment" => PlanKind.Aggregate,
        "Sort" => PlanKind.Sort,
        "Top" => PlanKind.Limit,
        "Filter" => PlanKind.Filter,
        "Compute Scalar" or "Sequence Project" or "Assert" => PlanKind.Compute,
        "Concatenation" or "Sequence" or "Switch" => PlanKind.Union,
        "Bitmap" => PlanKind.Materialize,
        "Parallelism" => PlanKind.Exchange,
        "Table-valued function" or "Remote Query" => PlanKind.Function,
        "Constant Scan" => PlanKind.Constant,
        _ => GetKind(name)
    };

    private static PlanKind GetKind(string name) => name.Split(' ')[^1] switch
    {
        "Spool" => PlanKind.Materialize,
        "Insert" or "Update" or "Delete" or "Merge" => PlanKind.Modify,
        _ => PlanKind.Other
    };
}
