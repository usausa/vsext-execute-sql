namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Syntax;

internal static class PostgresTokens
{
    public static bool IsWord(string sql, IReadOnlyList<SqlToken> tokens, int index, string word) =>
        (index >= 0) && (index < tokens.Count) && (tokens[index].Kind == SqlTokenKind.Word) && tokens[index].IsWord(sql, word);

    public static bool IsCreate(string sql, IReadOnlyList<SqlToken> tokens, string kind) =>
        IsWord(sql, tokens, 0, "CREATE") && IsWord(sql, tokens, IsWord(sql, tokens, 1, "OR") && IsWord(sql, tokens, 2, "REPLACE") ? 3 : 1, kind);

    public static bool IsTypeDefinition(string sql, IReadOnlyList<SqlToken> tokens) => IsCreate(sql, tokens, "TYPE") || IsCreate(sql, tokens, "DOMAIN") || IsCreate(sql, tokens, "EXTENSION");

    public static bool IsRoutine(string sql, IReadOnlyList<SqlToken> tokens) => IsCreate(sql, tokens, "FUNCTION") || IsCreate(sql, tokens, "PROCEDURE");
}
