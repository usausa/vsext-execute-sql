namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal sealed class WarningRule
{
    private const string RowCountFunction = "ROW_COUNT";

    private readonly HashSet<int> excludedStarts = [];

    public WarningRule(IReadOnlyList<ExecutionUnit> units)
    {
        for (var i = 1; i < units.Count; i++)
        {
            if (HasWord(units[i], RowCountFunction))
            {
                excludedStarts.Add(units[i - 1].Start);
            }
        }
    }

    public bool CanRead(ExecutionUnit unit) => !excludedStarts.Contains(unit.Start) && !((unit.Keyword == "SHOW") && (HasWord(unit, "WARNINGS") || HasWord(unit, "ERRORS")));

    private static bool HasWord(ExecutionUnit unit, string word) =>
        unit.Source.AsSpan(unit.Start, unit.End - unit.Start).Contains(word, StringComparison.OrdinalIgnoreCase) &&
        SqlScanner.Scan(unit.Text, SqlSyntax.MySql).Any(x => x.IsWord(unit.Text, word));
}
