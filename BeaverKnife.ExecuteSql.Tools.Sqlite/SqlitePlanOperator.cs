namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Text.RegularExpressions;

using BeaverKnife.ExecuteSql.Core.Plans;

internal static partial class SqlitePlanOperator
{
    private const string Automatic = "AUTOMATIC";

    [GeneratedRegex(@"^(?<name>SCAN|SEARCH) (?:(?<constant>(?:[0-9]+ )?CONSTANT ROWS?)|(?<table>.+?)(?: (?<detail>EXISTS))?(?: USING (?<detail>INTEGER PRIMARY KEY|PRIMARY KEY|AUTOMATIC (?:PARTIAL )?COVERING INDEX|(?:COVERING )?INDEX (?<index>.+?))(?: \((?<condition>.*)\))?)?(?: (?<detail>(?<virtual>VIRTUAL TABLE INDEX .*?)))?(?: (?<detail>LEFT-JOIN))?)$", RegexOptions.Singleline)]
    private static partial Regex TablePattern { get; }

    [GeneratedRegex(@"^(?<name>USE TEMP B-TREE FOR .*ORDER BY)$")]
    private static partial Regex SortPattern { get; }

    [GeneratedRegex(@"^(?<name>USE TEMP B-TREE FOR .+)$")]
    private static partial Regex AggregatePattern { get; }

    [GeneratedRegex(@"^(?:(?<name>BLOOM FILTER) ON (?<table>.+?) \((?<condition>.*)\)|(?<name>CREATE BLOOM FILTER))$", RegexOptions.Singleline)]
    private static partial Regex FilterPattern { get; }

    [GeneratedRegex(@"^(?:(?<name>USING INDEX) (?<index>.+)|(?<name>USING ROWID SEARCH) ON TABLE (?<table>.+)) (?<name>FOR IN-OPERATOR)$", RegexOptions.Singleline)]
    private static partial Regex InPattern { get; }

    [GeneratedRegex(@"^(?<name>MULTI-INDEX OR|INDEX [0-9]+|COMPOUND QUERY|LEFT-MOST SUBQUERY|UNION ALL|(?:UNION|INTERSECT|EXCEPT) USING TEMP B-TREE|MERGE \(.+\)|LEFT|RIGHT|SETUP|RECURSIVE STEP)$")]
    private static partial Regex UnionPattern { get; }

    [GeneratedRegex(@"^(?<name>CO-ROUTINE|MATERIALIZE) (?<table>.+)$", RegexOptions.Singleline)]
    private static partial Regex MaterializePattern { get; }

    [GeneratedRegex(@"^(?<name>(?:CORRELATED )?SCALAR SUBQUERY [0-9]+)$")]
    private static partial Regex ScalarPattern { get; }

    [GeneratedRegex(@"^(?<name>(?:REUSE )?(?:CORRELATED )?(?:LIST )?SUBQUERY [0-9]+)$")]
    private static partial Regex ListPattern { get; }

    [GeneratedRegex(@"^(?<name>RIGHT-JOIN) (?<table>.+)$", RegexOptions.Singleline)]
    private static partial Regex JoinPattern { get; }

    private static readonly (Regex Pattern, PlanKind Kind)[] Patterns =
    [
        (TablePattern, PlanKind.TableScan),
        (SortPattern, PlanKind.Sort),
        (AggregatePattern, PlanKind.Aggregate),
        (FilterPattern, PlanKind.Filter),
        (InPattern, PlanKind.IndexSeek),
        (UnionPattern, PlanKind.Union),
        (MaterializePattern, PlanKind.Materialize),
        (ScalarPattern, PlanKind.Compute),
        (ListPattern, PlanKind.Materialize),
        (JoinPattern, PlanKind.Join)
    ];

    public static bool IsTable(string text) => TablePattern.IsMatch(text);

    public static PlanOperator Create(int id, string text)
    {
        foreach (var (pattern, kind) in Patterns)
        {
            if (pattern.Match(text) is { Success: true } match)
            {
                return Create(id, text, kind == PlanKind.TableScan ? GetTableKind(match) : kind, match);
            }
        }

        return new PlanOperator(id, PlanKind.Other, text) { Properties = CreateProperties(text) };
    }

    public static IReadOnlyList<PlanSuggestion> FindMissingIndexes(PlanOperator root)
    {
        var temporaries = root.Enumerate().Where(static x => x.Kind == PlanKind.Materialize).Select(static x => x.Target?.Table).ToHashSet();
        return root.Enumerate()
            .Where(x => IsAutomatic(x) && !temporaries.Contains(x.Target?.Table))
            .Select(static x => new PlanSuggestion($"Add an index to '{x.Target?.Table}' ({x.Condition}).", null))
            .Distinct()
            .ToList();
    }

    private static PlanProperty[] CreateProperties(string text) => [new("Detail", text)];

    private static bool IsAutomatic(PlanOperator value) => value.Detail?.Contains(Automatic, StringComparison.Ordinal) ?? false;

    private static PlanKind GetTableKind(Match match)
    {
        if (match.Groups["constant"].Success)
        {
            return PlanKind.Constant;
        }

        if (match.Groups["virtual"].Success)
        {
            return PlanKind.Function;
        }

        return match.Groups["name"].Value == "SEARCH" ? PlanKind.IndexSeek : match.Groups["index"].Success || match.Groups["detail"].Captures.Any(static x => x.Value == "PRIMARY KEY") ? PlanKind.IndexScan : PlanKind.TableScan;
    }

    private static PlanOperator Create(int id, string text, PlanKind kind, Match match)
    {
        var table = Find(match, "table", " ");
        var index = Find(match, "index", " ");
        var value = new PlanOperator(id, kind, Find(match, "name", " ")!)
        {
            Detail = Find(match, "constant", " ") ?? GetDetail(match, index),
            Target = (table is null) && (index is null) ? null : new PlanObject { Table = table, Index = index },
            Condition = Find(match, "condition", " "),
            Properties = CreateProperties(text)
        };
        return IsAutomatic(value) ? value with { Warnings = ["An index is created for this query each time it is executed."] } : value;
    }

    private static string? GetDetail(Match match, string? index)
    {
        var detail = Find(match, "detail", ", ");
        return (detail is null) || (index is null) ? detail : detail.Replace($" {index}", string.Empty, StringComparison.Ordinal);
    }

    private static string? Find(Match match, string group, string separator)
    {
        var captures = match.Groups[group].Captures;
        return captures.Count == 0 ? null : String.Join(separator, captures.Select(static x => x.Value));
    }
}
