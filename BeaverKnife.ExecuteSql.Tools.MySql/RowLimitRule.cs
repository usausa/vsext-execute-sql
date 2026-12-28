namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class RowLimitRule
{
    private const string LimitVariable = "sql_select_limit";

    private const string WarningVariable = "warning_count";

    public static bool CanLimit(IReadOnlyList<ExecutionUnit> units) => !units.Any(IsAffected);

    private static bool IsAffected(ExecutionUnit unit)
    {
        var text = unit.Text;
        return (unit.Keyword == "EXECUTE") ||
            text.Contains(LimitVariable, StringComparison.OrdinalIgnoreCase) ||
            text.Contains(WarningVariable, StringComparison.OrdinalIgnoreCase) ||
            HasWord(text, "FOUND_ROWS") ||
            unit.Keyword switch
            {
                "SELECT" or "VALUES" or "TABLE" => text.Contains(":=", StringComparison.Ordinal) || HasWord(text, "INTO", "FOR", "LOCK"),
                "EXPLAIN" or "DESCRIBE" or "DESC" => HasWord(text, "SELECT", "TABLE"),
                _ => false
            };
    }

    private static bool HasWord(string text, params string[] words) => SqlScanner.Scan(text, SqlSyntax.MySql).Any(x => words.Any(y => x.IsWord(text, y)));
}
