namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Globalization;
using System.Text.RegularExpressions;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static partial class MySqlTreeReader
{
    private const string Format = "mysql-tree";

    private const string NotExecutable = "-> <not executable by iterator executor>";

    private const int IndentSize = 4;

    [GeneratedRegex(@"^(?<indent> *)-> (?<text>.*)$", RegexOptions.Singleline)]
    private static partial Regex Line { get; }

    [GeneratedRegex(@" +(?:\(actual time=[^ ]+?\.\.(?<time>[^ ]+) rows=(?<rows>[^ ]+) loops=(?<loops>[^ )]+)\)|(?<never>\(never executed\)))$")]
    private static partial Regex Actual { get; }

    [GeneratedRegex(@" +\(cost=(?:[^ ]+?\.\.)?(?<cost>[^ ]+) rows=(?<rows>[^ )]+)\)$")]
    private static partial Regex Estimate { get; }

    [GeneratedRegex(@"^(?:Hash|Batch input rows|Select #[0-9]+ \(subquery in .*\)|(?:Limit table size: .*|Disable deduplication|Repeat until convergence)(?:, .*)?)$")]
    private static partial Regex Heading { get; }

    [GeneratedRegex(@"^Select (?<id>#[0-9]+)")]
    private static partial Regex Select { get; }

    public static PlanEvent? Read(ExecutionUnit unit, PlanMode mode, string text)
    {
        if (text.StartsWith(NotExecutable, StringComparison.Ordinal))
        {
            return null;
        }

        var root = ReadTree(text);
        root.InitializeSelfMs();
        var separateMs = SeparateSelects(root);
        return new PlanEvent(mode, Format, text, new PlanStatement(unit.Code, unit.Keyword, MySqlPlanOperator.Create(root)) { Cost = root.TotalCost, ElapsedMs = root.TotalMs is { } totalMs ? Math.Round(totalMs + separateMs, 3) : null });
    }

    private static MySqlPlanNode ReadTree(string text)
    {
        var parents = new Stack<(int Level, MySqlPlanNode? Node, string? Heading)>();
        MySqlPlanNode? root = null;
        foreach (var line in JoinLines(text))
        {
            var match = Line.Match(line);
            var level = match.Groups["indent"].Length / IndentSize;
            while (parents.TryPeek(out var top) && (top.Level >= level))
            {
                parents.Pop();
            }

            var (parent, heading) = parents.TryPeek(out var upper) ? (upper.Node, upper.Heading) : (root, null);
            var content = match.Groups["text"].Value;
            if (Heading.IsMatch(content))
            {
                parents.Push((level, parent, content));
                continue;
            }

            var node = CreateNode(content, heading, (heading is not null) && (upper.Level == 0));
            parent?.Children.Add(node);
            root ??= node;
            parents.Push((level, node, null));
        }

        return root!;
    }

    private static IEnumerable<string> JoinLines(string text)
    {
        var lines = new List<string>();
        foreach (var line in text.TrimEnd('\n').Split('\n'))
        {
            if ((lines.Count > 0) && Line.IsMatch(line))
            {
                yield return String.Join('\n', lines);
                lines.Clear();
            }

            lines.Add(line);
        }

        yield return String.Join('\n', lines);
    }

    private static MySqlPlanNode CreateNode(string line, string? role, bool isSeparate)
    {
        var actual = Actual.Match(line);
        var rest = actual.Success ? line[..actual.Index] : line;
        var estimate = Estimate.Match(rest);
        var isExecuted = !actual.Groups["never"].Success;
        var loops = isExecuted ? ReadNumber(actual.Groups["loops"]) : 0;
        return new MySqlPlanNode(line, estimate.Success ? rest[..estimate.Index] : rest, role)
        {
            Cost = ReadNumber(estimate.Groups["cost"]),
            EstimatedRows = ReadNumber(estimate.Groups["rows"]) * Math.Max(1, loops ?? 1),
            ActualRows = isExecuted ? ReadNumber(actual.Groups["rows"]) * loops : 0,
            Loops = loops,
            ElapsedMs = isExecuted ? ReadNumber(actual.Groups["time"]) * loops : 0,
            IsSeparate = isSeparate
        };
    }

    private static double? ReadNumber(Group group) => Double.TryParse(group.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static double SeparateSelects(MySqlPlanNode root)
    {
        var total = 0d;
        foreach (var node in root.Children.Where(static x => x.IsSeparate))
        {
            var name = $"(select {Select.Match(node.Role!).Groups["id"].Value})";
            if (root.Enumerate().Where(x => x.Operation.Contains(name, StringComparison.Ordinal)).MaxBy(static x => x.SelfMs) is { } user)
            {
                user.Subtract(node);
            }
            else
            {
                total += node.TotalMs ?? 0;
            }
        }

        return total;
    }
}
