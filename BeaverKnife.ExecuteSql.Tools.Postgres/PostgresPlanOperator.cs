namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Syntax;

internal static class PostgresPlanOperator
{
    private static readonly string[] TableNames = ["Relation Name", "CTE Name", "Function Name", "Table Function Name", "Tuplestore Name", "Relations"];

    private static readonly string[] Predicates = ["Index Cond", "Recheck Cond", "TID Cond", "Hash Cond", "Merge Cond", "Join Filter", "Filter", "One-Time Filter", "Conflict Filter"];

    private static readonly string[] Keys = ["Function Call", "Table Function Call", "Order By", "Cache Key", "Window", "Group Key", "Sort Key"];

    public static PlanOperator Create(PostgresPlanNode node)
    {
        var id = 0;
        return Create(node, ref id);
    }

    private static PlanOperator Create(PostgresPlanNode node, ref int id)
    {
        var element = node.Element;
        var cost = element.FindNumber("Total Cost");
        var value = new PlanOperator(id++, GetKind(node), node.Name)
        {
            Detail = FormatDetail(node),
            Role = node.SubplanName,
            Target = CreateTarget(node),
            Condition = FormatCondition(node),
            EstimatedRows = element.FindNumber("Plan Rows") * Math.Max(1, node.Loops ?? 1),
            ActualRows = node.Name is "BitmapAnd" or "BitmapOr" ? null : RoundCount(element.FindNumber("Actual Rows") * node.Loops),
            Loops = node.Loops,
            Cost = cost,
            SelfCost = cost is null ? null : Math.Max(0, cost.Value - node.Children.Sum(static x => x.Element.FindNumber("Total Cost") ?? 0)),
            ElapsedMs = RoundTime(node.ElapsedMs),
            SelfMs = RoundTime(node.SelfMs),
            LogicalReads = RoundCount(node.LogicalReads),
            PhysicalReads = RoundCount(node.PhysicalReads),
            Workers = (int?)(element.FindNumber("Workers Launched") ?? element.FindNumber("Workers Planned")),
            Warnings = CreateWarnings(node).ToList(),
            Properties = element.EnumerateObject().Where(static x => x.Name != "Plans").Select(static x => new PlanProperty(x.Name, x.Value.FormatText())).ToList()
        };
        var children = new List<PlanOperator>();
        foreach (var child in node.Children)
        {
            children.Add(Create(child, ref id));
        }

        return value with { Children = children };
    }

    private static double? RoundTime(double? value) => value is { } number ? Math.Round(number, 3) : null;

    private static double? RoundCount(double? value) => value is { } number ? Math.Round(number) : null;

    private static string? FormatDetail(PostgresPlanNode node)
    {
        var element = node.Element;
        var parts = new[]
        {
            element.FindText("Parallel Aware") == "true" ? "Parallel" : null,
            (element.FindText("Partial Mode") is var mode) && (mode != "Simple") ? mode : null,
            element.FindText("Strategy"),
            element.FindText("Operation"),
            element.FindText("Command"),
            element.FindText("Join Type") is { } join ? $"{join} Join" : null,
            (element.FindText("Scan Direction") is var direction) && (direction != "Forward") ? direction : null
        };
        var detail = String.Join(' ', parts.Where(static x => x is not null));
        return detail.Length == 0 ? null : detail;
    }

    private static PlanObject? CreateTarget(PostgresPlanNode node)
    {
        var table = TableNames.Select(x => node.Element.FindText(x)).FirstOrDefault(static x => x is not null);
        var index = node.Element.FindText("Index Name");
        return (table ?? index) is null ? null : new PlanObject { Schema = node.Element.FindText("Schema"), Table = table, Index = index, Alias = node.Element.FindText("Alias") };
    }

    private static string? FormatCondition(PostgresPlanNode node)
    {
        var predicates = Predicates.Select(x => node.Element.FindText(x)).OfType<string>().ToList();
        var parts = Keys.Select(x => node.Element.FindText(x))
            .Prepend(predicates is [var predicate] ? TrimParentheses(predicate) : String.Join(" AND ", predicates))
            .Append(FormatGroupingSets(node));
        var condition = String.Join("; ", parts.Where(static x => !String.IsNullOrEmpty(x)));
        return condition.Length == 0 ? null : condition;
    }

    private static string TrimParentheses(string text)
    {
        var depth = 0;
        foreach (var token in SqlScanner.Scan(text, SqlSyntax.Postgres))
        {
            depth += token.Kind switch
            {
                SqlTokenKind.OpenParenthesis => 1,
                SqlTokenKind.CloseParenthesis => -1,
                _ => 0
            };
            if (depth == 0)
            {
                return (token.Kind == SqlTokenKind.CloseParenthesis) && (token.End == text.Length) ? text[1..^1] : text;
            }
        }

        return text;
    }

    private static string? FormatGroupingSets(PostgresPlanNode node)
    {
        var sets = node.Element.FindAll("Grouping Sets").SelectMany(static x => x.FindAll("Hash Keys").Concat(x.FindAll("Group Keys"))).Select(static x => $"({x.FormatText()})").ToList();
        return sets.Count == 0 ? null : $"GROUPING SETS ({String.Join(", ", sets)})";
    }

    private static IEnumerable<string> CreateWarnings(PostgresPlanNode node)
    {
        if (RoundCount(node.TemporaryWrites) is > 0 and var writes)
        {
            yield return $"Temporary files: {writes.ToString(CultureInfo.InvariantCulture)} pages";
        }

        if (node.Element.FindNumber("Lossy Heap Blocks") is > 0 and var blocks)
        {
            yield return $"Lossy Heap Blocks: {blocks.ToString(CultureInfo.InvariantCulture)}";
        }

        if ((node.Element.FindNumber("Workers Launched") is { } launched) && (node.Element.FindNumber("Workers Planned") is { } planned) && (launched < planned))
        {
            yield return $"Workers Launched: {launched.ToString(CultureInfo.InvariantCulture)} of {planned.ToString(CultureInfo.InvariantCulture)}";
        }
    }

    private static PlanKind GetKind(PostgresPlanNode node) => node.Name switch
    {
        "Seq Scan" or "Sample Scan" or "Foreign Scan" or "Tid Range Scan" => PlanKind.TableScan,
        "Index Scan" or "Index Only Scan" => node.Element.FindText("Index Cond") is null ? PlanKind.IndexScan : PlanKind.IndexSeek,
        "Bitmap Index Scan" => PlanKind.IndexSeek,
        "Bitmap Heap Scan" or "Tid Scan" => PlanKind.Lookup,
        "Nested Loop" or "Hash Join" or "Merge Join" => PlanKind.Join,
        "Aggregate" or "Group" or "WindowAgg" or "Unique" or "SetOp" => PlanKind.Aggregate,
        "Sort" or "Incremental Sort" => PlanKind.Sort,
        "Limit" => PlanKind.Limit,
        "Result" or "ProjectSet" or "Subquery Scan" => PlanKind.Compute,
        "Append" or "Merge Append" or "Recursive Union" or "BitmapAnd" or "BitmapOr" => PlanKind.Union,
        "Hash" or "Materialize" or "Memoize" or "CTE Scan" or "WorkTable Scan" or "Named Tuplestore Scan" => PlanKind.Materialize,
        "Gather" or "Gather Merge" => PlanKind.Exchange,
        "ModifyTable" or "LockRows" => PlanKind.Modify,
        "Function Scan" or "Table Function Scan" => PlanKind.Function,
        "Values Scan" => PlanKind.Constant,
        _ => PlanKind.Other
    };
}
