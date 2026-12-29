namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class PlanTable
{
    public static (IReadOnlyList<ResultColumn> Columns, IReadOnlyList<string?[]> Rows) Create(PlanOperator root)
    {
        var lines = GetLines(root, string.Empty, string.Empty).ToList();
        var columns = CreateColumns(root).Where(x => lines.Exists(line => x.GetText(line.Operator) is not null)).ToList();
        return (
            [CreateColumn("operation", ColumnKind.Text), .. columns.Select(static x => CreateColumn(x.Name, x.Kind))],
            lines.ConvertAll(line => (string?[])[line.Prefix + FormatOperation(line.Operator), .. columns.Select(x => x.GetText(line.Operator) ?? string.Empty)]));
    }

    private static IEnumerable<(string Prefix, PlanOperator Operator)> GetLines(PlanOperator value, string prefix, string indent)
    {
        yield return (prefix, value);
        for (var i = 0; i < value.Children.Count; i++)
        {
            var isLast = i == value.Children.Count - 1;
            foreach (var line in GetLines(value.Children[i], indent + (isLast ? "└ " : "├ "), indent + (isLast ? "  " : "│ ")))
            {
                yield return line;
            }
        }
    }

    private static IEnumerable<PlanColumn> CreateColumns(PlanOperator root)
    {
        var totalTime = root.Enumerate().Sum(static x => x.SelfMs);
        var totalCost = root.Enumerate().Sum(static x => x.SelfCost);
        yield return new PlanColumn("object", ColumnKind.Text, static x => PlanText.FormatTarget(x.Target));
        yield return CreateNumber("est", static x => x.EstimatedRows);
        yield return CreateNumber("actual", static x => x.ActualRows);
        yield return CreateNumber("x", static x => x.EstimatedRows > 0 ? x.ActualRows / x.EstimatedRows : null);
        yield return CreateNumber("loops", static x => x.Loops);
        yield return new PlanColumn("self ms", ColumnKind.Number, static x => x.SelfMs is { } value ? PlanText.FormatTime(value) : null);
        yield return totalTime > 0 ? CreateRatio("time%", static x => x.SelfMs, totalTime) : CreateRatio("cost%", static x => x.SelfCost, totalCost);
        yield return CreateNumber("reads", static x => x.LogicalReads);
        yield return new PlanColumn("condition", ColumnKind.Text, static x => x.Condition);
    }

    private static PlanColumn CreateRatio(string name, Func<PlanOperator, double?> getValue, double? total) =>
        CreateNumber(name, x => (total > 0) && (getValue(x) is { } value) ? Math.Round(value * 100 / total.Value) : null);

    private static PlanColumn CreateNumber(string name, Func<PlanOperator, double?> getValue) =>
        new(name, ColumnKind.Number, x => getValue(x) is { } value ? PlanText.FormatNumber(value) : null);

    private static string FormatOperation(PlanOperator value) =>
        $"{value.Name}{(value.Detail is null ? string.Empty : $" ({value.Detail})")}{(value.Role is null ? string.Empty : $" [{value.Role}]")}";

    private static ResultColumn CreateColumn(string name, ColumnKind kind) => new(name, string.Empty, kind, null);

    private sealed record PlanColumn(string Name, ColumnKind Kind, Func<PlanOperator, string?> GetText);
}
