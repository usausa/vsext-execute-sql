namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;

internal static class MySqlTokens
{
    private const int DefinerLength = 3;

    public static bool IsWord(string sql, IReadOnlyList<SqlToken> tokens, int index, string word) =>
        (index >= 0) && (index < tokens.Count) && (tokens[index].Kind == SqlTokenKind.Word) && tokens[index].IsWord(sql, word);

    public static bool IsSymbol(string sql, IReadOnlyList<SqlToken> tokens, int index, string symbol) =>
        (index >= 0) && (index < tokens.Count) && tokens[index].IsWord(sql, symbol);

    public static string GetWord(string sql, SqlToken token) => token.Kind == SqlTokenKind.Word ? sql[token.Start..token.End].ToUpperInvariant() : string.Empty;

    public static bool IsRoutine(string sql, IReadOnlyList<SqlToken> tokens)
    {
        var index = SkipMarks(tokens, 0);
        if (!IsWord(sql, tokens, index, "CREATE") && !IsWord(sql, tokens, index, "ALTER"))
        {
            return false;
        }

        index = SkipMarks(tokens, index + 1);
        for (var i = IsWord(sql, tokens, index, "DEFINER") ? index + DefinerLength : index; i < tokens.Count; i++)
        {
            if ((tokens[i].Kind == SqlTokenKind.Word) && !IsSymbol(sql, tokens, i - 1, "."))
            {
                return GetWord(sql, tokens[i]) is "PROCEDURE" or "FUNCTION" or "TRIGGER" or "EVENT";
            }
        }

        return false;
    }

    private static int SkipMarks(IReadOnlyList<SqlToken> tokens, int start)
    {
        var index = start;
        while ((index < tokens.Count) && tokens[index].IsCommentMark)
        {
            index++;
        }

        return index;
    }
}
