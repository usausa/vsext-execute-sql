namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class PostgresExplain
{
    private const string Estimated = "EXPLAIN (VERBOSE, SETTINGS, FORMAT JSON) ";

    private const string Actual = "EXPLAIN (ANALYZE, VERBOSE, BUFFERS, SETTINGS, WAL, FORMAT JSON) ";

    private static readonly HashSet<string> QueryKeywords = ["SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "VALUES", "TABLE", "WITH", "EXECUTE"];

    private static readonly HashSet<string> SessionKeywords =
    [
        "SET", "RESET", "BEGIN", "START", "COMMIT", "END", "ROLLBACK", "ABORT", "SAVEPOINT", "RELEASE", "PREPARE", "DEALLOCATE"
    ];

    public static string? FindPrefix(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens, PlanMode mode) => mode switch
    {
        PlanMode.Estimated when IsQuery(unit, tokens) || (unit.Keyword == "DECLARE") => Estimated,
        PlanMode.Actual when IsQuery(unit, tokens) => Actual,
        _ => null
    };

    public static bool ChangesSession(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens) =>
        SessionKeywords.Contains(unit.Keyword) && !PostgresTokens.IsWord(unit.Text, tokens, 1, "PREPARED") && !((unit.Keyword == "PREPARE") && PostgresTokens.IsWord(unit.Text, tokens, 1, "TRANSACTION"));

    public static bool ReturnsRows(ExecutionUnit unit) => (unit.Keyword != "CREATE") && !PostgresChangeFinder.Find(unit).Any(static x => x.Keyword == "INTO");

    private static bool IsQuery(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens) => QueryKeywords.Contains(unit.Keyword) || CreatesFromQuery(unit.Text, tokens);

    private static bool CreatesFromQuery(string sql, IReadOnlyList<SqlToken> tokens)
    {
        if (!PostgresTokens.IsWord(sql, tokens, 0, "CREATE"))
        {
            return false;
        }

        var kind = 1;
        while (PostgresTokens.IsWord(sql, tokens, kind, "GLOBAL") || PostgresTokens.IsWord(sql, tokens, kind, "LOCAL") || PostgresTokens.IsWord(sql, tokens, kind, "TEMPORARY") || PostgresTokens.IsWord(sql, tokens, kind, "TEMP") || PostgresTokens.IsWord(sql, tokens, kind, "UNLOGGED"))
        {
            kind++;
        }

        return (PostgresTokens.IsWord(sql, tokens, kind, "TABLE") || (PostgresTokens.IsWord(sql, tokens, kind, "MATERIALIZED") && PostgresTokens.IsWord(sql, tokens, kind + 1, "VIEW"))) && HasQuery(sql, tokens, kind);
    }

    private static bool HasQuery(string sql, IReadOnlyList<SqlToken> tokens, int start)
    {
        var depth = 0;
        for (var i = start; i < tokens.Count; i++)
        {
            switch (tokens[i].Kind)
            {
                case SqlTokenKind.OpenParenthesis:
                    depth++;
                    break;
                case SqlTokenKind.CloseParenthesis:
                    depth--;
                    break;
                case SqlTokenKind.Word when (depth == 0) && tokens[i].IsWord(sql, "AS"):
                    return true;
            }
        }

        return false;
    }
}
