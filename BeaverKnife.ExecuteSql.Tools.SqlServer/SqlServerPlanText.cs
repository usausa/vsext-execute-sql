namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Text.RegularExpressions;
using System.Xml.Linq;

internal static partial class SqlServerPlanText
{
    private const string Or = " OR ";

    public static string? FormatCondition(List<XElement> elements)
    {
        var parts = new[]
        {
            String.Join(" AND ", FormatPredicates(elements)),
            String.Join(", ", FindColumns(elements, "GroupBy", "PartitionColumns")),
            String.Join(", ", elements.Where(static x => x.Is("OrderByColumn")).Select(FormatOrder))
        };
        var condition = String.Join("; ", parts.Where(static x => x.Length > 0).Distinct());
        return condition.Length == 0 ? null : condition;
    }

    private static List<string> FormatPredicates(List<XElement> elements)
    {
        var left = FindColumns(elements, "HashKeysProbe", "OuterSideJoinColumns");
        var right = FindColumns(elements, "HashKeysBuild", "InnerSideJoinColumns");
        var reversed = FormatPairs(right, left);
        var values = elements.Where(static x => x.Is("Predicate", "ProbeResidual", "Residual", "TopExpression"))
            .Select(FormatScalar)
            .Where(x => x != reversed)
            .Prepend(FormatPairs(left, right))
            .Prepend(FormatSeeks(elements.Where(static x => x.Is("SeekPredicate", "SeekPredicateNew"))))
            .Where(static x => x.Length > 0)
            .Distinct()
            .ToList();
        return values.Count > 1 ? values.ConvertAll(static x => x.Contains(Or, StringComparison.Ordinal) ? $"({x})" : x) : values;
    }

    private static string FormatSeeks(IEnumerable<XElement> seeks)
    {
        var values = seeks.Select(static x => String.Join(" AND ", x.Descendants().Where(static y => y.Is("Prefix", "StartRange", "EndRange")).Select(FormatRange))).Where(static x => x.Length > 0).Distinct().ToList();
        return String.Join(Or, values);
    }

    private static string FormatRange(XElement range)
    {
        var symbol = range.FindText("ScanType") switch
        {
            "EQ" => "=",
            "GE" => ">=",
            "GT" => ">",
            "LE" => "<=",
            "LT" => "<",
            "NE" => "<>",
            var x => $" {x} "
        };
        var expressions = range.Find("RangeExpressions")?.FindAll("ScalarOperator").Select(FormatExpression) ?? [];
        return String.Join(" AND ", (range.Find("RangeColumns")?.FindAll("ColumnReference") ?? []).Zip(expressions, (column, value) => $"{column.FindName("Column")}{symbol}{value}"));
    }

    private static string FormatPairs(List<string> left, List<string> right) =>
        left.Count == right.Count ? String.Join(" AND ", left.Zip(right, static (x, y) => $"{x}={y}")) : String.Join(", ", left.Count == 0 ? right : left);

    private static List<string> FindColumns(IEnumerable<XElement> elements, params string[] names) =>
        elements.Where(x => x.Is(names)).SelectMany(static x => x.FindAll("ColumnReference")).Select(FormatColumn).ToList();

    private static string FormatColumn(XElement column) =>
        (column.FindName("Alias") ?? column.FindTable()) is { } table ? $"{table}.{column.FindName("Column")}" : column.FindName("Column") ?? string.Empty;

    private static string FormatOrder(XElement order) =>
        String.Concat(order.FindAll("ColumnReference").Select(FormatColumn)) + (order.IsTrue("Ascending") ? string.Empty : " DESC");

    private static string FormatScalar(XElement element) => element.Find("ScalarOperator") is { } scalar ? FormatExpression(scalar) : string.Empty;

    private static string FormatExpression(XElement scalar) => ShortenNames(scalar.FindText("ScalarString") ?? string.Empty);

    public static IReadOnlyList<string> FormatWarnings(XElement? warnings) => warnings is null
        ? []
        : [.. warnings.Attributes().Where(static x => x.Value is "1" or "true").Select(static x => x.Name.LocalName), .. warnings.Elements().Select(FormatWarning)];

    private static string FormatWarning(XElement warning)
    {
        var values = String.Join(", ", warning.Attributes().Select(static x => $"{x.Name.LocalName}={ShortenNames(x.Value)}").Concat(warning.FindAll("ColumnReference").Select(FormatColumn)));
        return values.Length == 0 ? warning.Name.LocalName : $"{warning.Name.LocalName}: {values}";
    }

    private static string ShortenNames(string expression) => NamePattern.Replace(expression, static match =>
    {
        if (match.Groups["alias"].Success)
        {
            return string.Empty;
        }

        var parts = match.Groups["part"].Captures;
        return parts.Count == 0 ? match.Value : String.Join('.', parts.Skip(parts.Count - 2).Select(static x => PlainNamePattern.IsMatch(x.Value) ? x.Value[1..^1] : x.Value));
    });

    [GeneratedRegex(@"'(?:[^']|'')*'|(?<part>\[(?:[^\]]|\]\])*\]|[#@][\w@#$]*(?=\.\[))(?:\.(?<part>\[(?:[^\]]|\]\])*\]))*(?<alias> as (?=\[))?", RegexOptions.ExplicitCapture)]
    private static partial Regex NamePattern { get; }

    [GeneratedRegex(@"^\[[\w@#$]+\]$")]
    private static partial Regex PlainNamePattern { get; }
}
