namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class SqliteChangeFinder
{
    private static readonly HashSet<string> ReadKeywords = ["SELECT", "VALUES", "EXPLAIN", "BEGIN", "COMMIT", "END", "ROLLBACK", "SAVEPOINT", "RELEASE"];

    private static readonly HashSet<string> ReadPragmas = new(StringComparer.OrdinalIgnoreCase)
    {
        "table_info",
        "table_xinfo",
        "table_list",
        "index_info",
        "index_xinfo",
        "index_list",
        "foreign_key_list",
        "foreign_key_check",
        "database_list",
        "collation_list",
        "function_list",
        "module_list",
        "pragma_list",
        "compile_options",
        "integrity_check",
        "quick_check"
    };

    public static StatementChange? Find(ExecutionUnit unit)
    {
        if (ReadKeywords.Contains(unit.Keyword) || ((unit.Keyword == "PRAGMA") && ReadPragmas.Contains(FindPragma(unit.Text))))
        {
            return null;
        }

        return new StatementChange(unit.Keyword, (unit.Keyword is "UPDATE" or "DELETE") && !HasWhere(unit.Text));
    }

    public static bool IsRowChange(ExecutionUnit unit) => unit.Keyword is "INSERT" or "UPDATE" or "DELETE" or "REPLACE";

    private static string FindPragma(string text)
    {
        var tokens = SqlScanner.Scan(text, SqlSyntax.Sqlite).Take(4).ToList();
        var index = (tokens.Count == 4) && tokens[2].IsWord(text, ".") ? 3 : 1;
        return index < tokens.Count ? text[tokens[index].Start..tokens[index].End] : string.Empty;
    }

    private static bool HasWhere(string text)
    {
        var depth = 0;
        foreach (var token in SqlScanner.Scan(text, SqlSyntax.Sqlite))
        {
            switch (token.Kind)
            {
                case SqlTokenKind.OpenParenthesis:
                    depth++;
                    break;
                case SqlTokenKind.CloseParenthesis:
                    depth--;
                    break;
                case SqlTokenKind.Word when (depth == 0) && token.IsWord(text, "WHERE"):
                    return true;
            }
        }

        return false;
    }
}
