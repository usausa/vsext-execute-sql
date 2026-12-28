namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class PostgresChangeFinder
{
    private static readonly HashSet<string> ReadKeywords =
    [
        "SELECT", "VALUES", "TABLE", "SHOW", "SET", "RESET", "BEGIN", "START", "COMMIT", "END", "ROLLBACK", "ABORT", "SAVEPOINT", "RELEASE", "DECLARE", "FETCH", "MOVE", "CLOSE",
        "DEALLOCATE", "DISCARD", "LISTEN", "UNLISTEN"
    ];

    public static IReadOnlyList<StatementChange> Find(ExecutionUnit unit)
    {
        var text = unit.Text;
        var tokens = SqlScanner.Scan(text, SqlSyntax.Postgres).ToList();
        var start = FindExecuted(text, tokens);
        if (start < 0)
        {
            return [];
        }

        var changes = new List<StatementChange>();
        var main = StatementReader.FindMain(text, tokens, start);
        if (!ReadKeywords.Contains(GetText(text, tokens[main])) || PostgresTokens.IsWord(text, tokens, main + 1, "PREPARED") || AllowsChanges(text, tokens, main))
        {
            changes.Add(CreateChange(text, tokens, main));
        }

        if (PostgresTokens.IsRoutine(text, tokens) || PostgresTokens.IsCreate(text, tokens, "RULE"))
        {
            return changes;
        }

        for (var i = main == start ? main + 1 : start; i < tokens.Count; i++)
        {
            if ((i != main) && (tokens[i].Kind == SqlTokenKind.Word) && (FindPart(text, tokens, i) is { } change))
            {
                changes.Add(change);
            }
        }

        return changes;
    }

    private static int FindExecuted(string text, List<SqlToken> tokens)
    {
        var start = tokens.FindIndex(static x => x.Kind == SqlTokenKind.Word);
        if (PostgresTokens.IsWord(text, tokens, start, "EXPLAIN"))
        {
            return FindExplained(text, tokens, start + 1);
        }

        if (PostgresTokens.IsWord(text, tokens, start, "PREPARE"))
        {
            var index = tokens.FindIndex(start, x => (x.Kind == SqlTokenKind.Word) && x.IsWord(text, "AS"));
            return (index < 0) || (index + 1 == tokens.Count) ? start : index + 1;
        }

        return start;
    }

    private static int FindExplained(string text, List<SqlToken> tokens, int start)
    {
        var index = start;
        var isExecuted = false;
        if ((index < tokens.Count) && (tokens[index].Kind == SqlTokenKind.OpenParenthesis))
        {
            for (; (index < tokens.Count) && (tokens[index].Kind != SqlTokenKind.CloseParenthesis); index++)
            {
                isExecuted |= IsAnalyze(text, tokens, index);
            }
        }
        else
        {
            for (; IsAnalyze(text, tokens, index) || PostgresTokens.IsWord(text, tokens, index, "VERBOSE"); index++)
            {
                isExecuted |= IsAnalyze(text, tokens, index);
            }
        }

        return isExecuted && (index < tokens.Count) ? tokens.FindIndex(index, static x => x.Kind == SqlTokenKind.Word) : -1;
    }

    private static bool IsAnalyze(string text, List<SqlToken> tokens, int index) =>
        PostgresTokens.IsWord(text, tokens, index, "ANALYZE") || PostgresTokens.IsWord(text, tokens, index, "ANALYSE");

    private static bool AllowsChanges(string text, List<SqlToken> tokens, int main) => GetText(text, tokens[main]) switch
    {
        "SHOW" => false,
        "BEGIN" or "START" or "SET" when Enumerable.Range(main, tokens.Count - main).Any(x => PostgresTokens.IsWord(text, tokens, x, "READ") && PostgresTokens.IsWord(text, tokens, x + 1, "WRITE")) => true,
        _ => text.Contains("transaction_read_only", StringComparison.OrdinalIgnoreCase)
    };

    private static StatementChange? FindPart(string text, List<SqlToken> tokens, int index) => GetText(text, tokens[index]) switch
    {
        "INSERT" or "UPDATE" or "DELETE" or "MERGE" when IsQueryStart(text, tokens, index) => CreateChange(text, tokens, index),
        "UPDATE" or "SHARE" when IsLock(text, tokens, index - 1) => new StatementChange($"FOR {GetText(text, tokens[index])}", false),
        "INTO" when !(PostgresTokens.IsWord(text, tokens, index - 1, "INSERT") || PostgresTokens.IsWord(text, tokens, index - 1, "MERGE")) => new StatementChange("INTO", false),
        _ => null
    };

    private static bool IsQueryStart(string text, List<SqlToken> tokens, int index) =>
        (tokens[index - 1].Kind == SqlTokenKind.OpenParenthesis) &&
        (PostgresTokens.IsWord(text, tokens, index - 2, "AS") || PostgresTokens.IsWord(text, tokens, index - 2, "MATERIALIZED") || PostgresTokens.IsWord(text, tokens, index - 2, "COPY"));

    private static bool IsLock(string text, List<SqlToken> tokens, int index)
    {
        var last = PostgresTokens.IsWord(text, tokens, index, "KEY") ? index - 1 : index;
        return PostgresTokens.IsWord(text, tokens, PostgresTokens.IsWord(text, tokens, last, "NO") ? last - 1 : last, "FOR");
    }

    private static StatementChange CreateChange(string text, List<SqlToken> tokens, int index)
    {
        var keyword = GetText(text, tokens[index]);
        return new StatementChange(keyword, (keyword is "UPDATE" or "DELETE") && !HasWhere(text, tokens, index + 1));
    }

    private static bool HasWhere(string text, List<SqlToken> tokens, int start)
    {
        var depth = 0;
        for (var i = start; (i < tokens.Count) && (depth >= 0); i++)
        {
            switch (tokens[i].Kind)
            {
                case SqlTokenKind.OpenParenthesis:
                    depth++;
                    break;
                case SqlTokenKind.CloseParenthesis:
                    depth--;
                    break;
                case SqlTokenKind.Word when (depth == 0) && tokens[i].IsWord(text, "WHERE") && !tokens[i - 1].IsWord(text, "."):
                    return true;
            }
        }

        return false;
    }

    private static string GetText(string text, SqlToken token) => text[token.Start..token.End].ToUpperInvariant();
}
