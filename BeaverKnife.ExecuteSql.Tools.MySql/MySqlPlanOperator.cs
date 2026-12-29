namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Text.RegularExpressions;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Plans;

internal static partial class MySqlPlanOperator
{
    private const string NoCondition = "(no condition)";

    private static readonly (string Prefix, PlanKind Kind)[] Kinds =
    [
        ("Filter", PlanKind.Filter),
        ("Sort", PlanKind.Sort),
        ("Limit", PlanKind.Limit),
        ("Offset", PlanKind.Limit),
        ("Aggregate", PlanKind.Aggregate),
        ("Group", PlanKind.Aggregate),
        ("Window", PlanKind.Aggregate),
        ("Count rows", PlanKind.Aggregate),
        ("Remove duplicate", PlanKind.Aggregate),
        ("Union", PlanKind.Union),
        ("Intersect", PlanKind.Union),
        ("Except", PlanKind.Union),
        ("Append", PlanKind.Union),
        ("Deduplicate rows", PlanKind.Union),
        ("Materialize", PlanKind.Materialize),
        ("Temporary table", PlanKind.Materialize),
        ("Invalidate", PlanKind.Materialize),
        ("Stream", PlanKind.Materialize),
        ("Insert", PlanKind.Modify),
        ("Replace", PlanKind.Modify),
        ("Update", PlanKind.Modify),
        ("Delete", PlanKind.Modify),
        ("Rows fetched", PlanKind.Constant),
        ("Zero", PlanKind.Constant),
        ("Constant row", PlanKind.Constant)
    ];

    [GeneratedRegex(@"^(?<name>Table scan|Sample scan|Scan new records|Constant row|Count rows|Insert|Replace|Update|Delete) (?:on|from|in|into) (?<table>.+)$|^(?<name>Update) (?<table>.+)$", RegexOptions.Singleline)]
    private static partial Regex Table { get; }

    [GeneratedRegex(@"^(?<name>(?:(?:Single-row|Multi-range) )?(?:covering index|index|full-text index) (?<operation>[a-z -]+?)(?: \(Multi-Range Read\))?) on (?<table>.+?)(?: using (?<index>[^ ,]+))?(?<rest>(?: \(| over |, with ).*)?$", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Index { get; }

    [GeneratedRegex(@"^(?:(?<name>[^:]+): (?<condition>.+)|(?<name>[^:]+?) \((?<detail>[^()]*(?:\([^()]*\)[^()]*)*)\))$", RegexOptions.Singleline)]
    private static partial Regex Other { get; }

    [GeneratedRegex(@"^(?<name>[^(]*join[^(]*?)(?: (?<condition>\(.+))?$", RegexOptions.Singleline)]
    private static partial Regex Join { get; }

    [GeneratedRegex(@" \((?<detail>buffered|immediate|reverse|re-planned for each iteration)\)")]
    private static partial Regex Detail { get; }

    public static PlanOperator Create(MySqlPlanNode node)
    {
        var id = 0;
        return Create(node, ref id);
    }

    private static PlanOperator Create(MySqlPlanNode node, ref int id)
    {
        var value = Describe(id++, node.Operation) with
        {
            Role = node.Role,
            EstimatedRows = node.EstimatedRows,
            ActualRows = node.ActualRows,
            Loops = node.Loops,
            Cost = node.Cost,
            SelfCost = node.SelfCost,
            ElapsedMs = Round(node.ElapsedMs),
            SelfMs = Round(node.SelfMs),
            Properties = [new PlanProperty("operation", node.Line)]
        };
        var children = new List<PlanOperator>();
        foreach (var child in node.Children)
        {
            children.Add(Create(child, ref id));
        }

        return value with { Children = children };
    }

    private static double? Round(double? value) => value is { } number ? Math.Round(number, 3) : null;

    private static PlanOperator Describe(int id, string operation)
    {
        var details = String.Join(' ', Detail.Matches(operation).Select(static x => x.Groups["detail"].Value).Distinct());
        var text = Detail.Replace(operation, string.Empty);
        var detail = details.Length == 0 ? null : details;
        if (Table.Match(text) is { Success: true } table)
        {
            var name = table.Groups["name"].Value;
            return new PlanOperator(id, GetKind(name), name) { Detail = detail, Target = new PlanObject { Table = table.Groups["table"].Value } };
        }

        if (Index.Match(text) is { Success: true } index)
        {
            return new PlanOperator(id, index.Groups["operation"].Value == "scan" ? PlanKind.IndexScan : PlanKind.IndexSeek, index.Groups["name"].Value)
            {
                Detail = detail,
                Target = new PlanObject { Table = index.Groups["table"].Value, Index = GetText(index.Groups["index"]) },
                Condition = FormatCondition(index.Groups["rest"].Value)
            };
        }

        if (Join.Match(text) is { Success: true } join)
        {
            return new PlanOperator(id, PlanKind.Join, join.Groups["name"].Value) { Detail = detail, Condition = FormatCondition(join.Groups["condition"].Value) };
        }

        if (Other.Match(text) is { Success: true } other)
        {
            var name = other.Groups["name"].Value;
            return new PlanOperator(id, GetKind(name), name) { Detail = GetText(other.Groups["detail"]) ?? detail, Condition = FormatCondition(other.Groups["condition"].Value) };
        }

        return new PlanOperator(id, GetKind(text), text) { Detail = detail };
    }

    private static PlanKind GetKind(string name) => name is "Table scan" or "Sample scan" or "Scan new records"
        ? PlanKind.TableScan
        : Kinds.FirstOrDefault(x => name.StartsWith(x.Prefix, StringComparison.Ordinal)).Kind;

    private static string? GetText(Group group) => group.Success ? group.Value : null;

    private static string? FormatCondition(string text)
    {
        var condition = text.TrimStart(' ', ',');
        condition = condition.StartsWith("over ", StringComparison.Ordinal) ? condition["over ".Length..] : condition;
        if (condition is "" or NoCondition)
        {
            return null;
        }

        var trimmed = PlanCondition.TrimParentheses(condition.Replace('#', '_'), SqlSyntax.MySql);
        return trimmed.Length < condition.Length ? condition[1..^1] : condition;
    }
}
