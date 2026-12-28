namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Syntax;

public static class StatementReader
{
    private static readonly HashSet<string> MainKeywords = new(["SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "REPLACE", "VALUES", "TABLE"], StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<ExecutionUnit> Read(string sql, SqlSyntax syntax, Func<string, IReadOnlyList<SqlToken>, bool> isComplete)
    {
        var units = new List<ExecutionUnit>();
        var tokens = new List<SqlToken>();
        var start = 0;
        foreach (var token in SqlScanner.Scan(sql, syntax))
        {
            tokens.Add(token);
            if ((token.Kind == SqlTokenKind.Semicolon) && isComplete(sql, tokens))
            {
                AddUnit(units, sql, start, tokens);
                tokens.Clear();
                start = token.End;
            }
        }

        AddUnit(units, sql, start, tokens);
        return units;
    }

    public static int FindMain(string sql, IReadOnlyList<SqlToken> tokens, int start)
    {
        if (!tokens[start].IsWord(sql, "WITH"))
        {
            return start;
        }

        var depth = 0;
        for (var i = start + 1; i < tokens.Count; i++)
        {
            switch (tokens[i].Kind)
            {
                case SqlTokenKind.OpenParenthesis:
                    depth++;
                    break;
                case SqlTokenKind.CloseParenthesis:
                    depth--;
                    break;
                case SqlTokenKind.Word when (depth == 0) && !IsQueryName(sql, tokens[i - 1]) && MainKeywords.Contains(sql[tokens[i].Start..tokens[i].End]):
                    return i;
            }
        }

        return start;
    }

    public static void AddUnit(ICollection<ExecutionUnit> units, string sql, int start, IReadOnlyList<SqlToken> tokens)
    {
        if (tokens is [] or [{ Kind: SqlTokenKind.Semicolon }])
        {
            return;
        }

        units.Add(new ExecutionUnit(sql, start, tokens[^1].End)
        {
            CodeStart = tokens[0].Start,
            Keyword = FindKeyword(sql, tokens)
        });
    }

    private static bool IsQueryName(string sql, SqlToken previous) => previous.IsWord(sql, "WITH") || previous.IsWord(sql, "RECURSIVE") || previous.IsWord(sql, ",");

    private static string FindKeyword(string sql, IReadOnlyList<SqlToken> tokens)
    {
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == SqlTokenKind.Word)
            {
                var token = tokens[FindMain(sql, tokens, i)];
                return sql[token.Start..token.End].ToUpperInvariant();
            }
        }

        return string.Empty;
    }
}
