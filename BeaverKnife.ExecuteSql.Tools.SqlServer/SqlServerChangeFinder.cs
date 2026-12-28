namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class SqlServerChangeFinder
{
    private static readonly HashSet<string> ReadKeywords =
    [
        "SELECT", "WITH", "DECLARE", "SET", "PRINT", "USE", "IF", "ELSE", "WHILE", "BREAK", "CONTINUE", "GOTO", "RETURN", "BEGIN", "END", "SAVE", "COMMIT", "ROLLBACK",
        "OPEN", "FETCH", "CLOSE", "DEALLOCATE", "WAITFOR", "RAISERROR", "THROW"
    ];

    private static readonly HashSet<string> ChangeKeywords =
    [
        "INSERT", "UPDATE", "DELETE", "MERGE", "INTO", "EXEC", "EXECUTE", "CREATE", "ALTER", "DROP", "TRUNCATE", "GRANT", "REVOKE", "DENY", "BACKUP", "RESTORE", "DBCC", "KILL",
        "SHUTDOWN", "RECONFIGURE", "BULK", "CHECKPOINT", "WRITETEXT", "UPDATETEXT", "OPENQUERY", "OPENROWSET", "OPENDATASOURCE", "RECEIVE", "CONVERSATION"
    ];

    private static readonly HashSet<string> StatementKeywords =
    [
        "SELECT", "INSERT", "UPDATE", "DELETE", "MERGE", "EXEC", "EXECUTE", "DECLARE", "IF", "ELSE", "WHILE", "BEGIN", "END", "PRINT", "RETURN", "CREATE", "ALTER", "DROP", "TRUNCATE",
        "COMMIT", "ROLLBACK"
    ];

    private static readonly HashSet<string> ActionPrefixes = ["FOR", "THEN", "GRANT", "DENY", "REVOKE", ","];

    private static readonly HashSet<string> Modules = ["PROC", "PROCEDURE", "FUNCTION", "TRIGGER", "VIEW"];

    public static IReadOnlyList<StatementChange> Find(ExecutionUnit unit)
    {
        var text = unit.Text;
        var words = ReadWords(text).ToList();
        if (IsModule(words))
        {
            return [new StatementChange(words[0], false)];
        }

        var changes = new List<StatementChange>();
        var isStart = true;
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i] is ";" or "(")
            {
                isStart |= words[i] == ";";
                continue;
            }

            if (IsChange(words, i) || (isStart && !ReadKeywords.Contains(words[i])))
            {
                changes.Add(new StatementChange(words[i], IsRowChange(words, i) && !HasWhere(words, i + 1)));
            }

            if ((words[i] == "NEXT") && (i + 2 < words.Count) && (words[i + 1] == "VALUE") && (words[i + 2] == "FOR"))
            {
                changes.Add(new StatementChange("NEXT VALUE FOR", false));
            }

            isStart = false;
        }

        return changes;
    }

    public static bool IsModule(ExecutionUnit unit) => IsModule(ReadWords(unit.Text).Take(4).ToList());

    private static IEnumerable<string> ReadWords(string text) => SqlScanner.Scan(text, SqlSyntax.SqlServer).Select(x => GetWord(text, x));

    private static string GetWord(string text, SqlToken token) =>
        token.Kind == SqlTokenKind.StringLiteral ? "'" : text[token.Start..token.End].ToUpperInvariant();

    private static bool IsModule(List<string> words)
    {
        if (words is not ["CREATE" or "ALTER", _, ..])
        {
            return false;
        }

        var index = words is [_, "OR", "ALTER", _, ..] ? 3 : 1;
        return Modules.Contains(words[index]);
    }

    private static bool IsChange(List<string> words, int index) =>
        ChangeKeywords.Contains(words[index]) && ((index == 0) || !(ActionPrefixes.Contains(words[index - 1]) || IsReferentialAction(words, index)));

    private static bool IsReferentialAction(List<string> words, int index) =>
        (words[index - 1] == "ON") && (index + 1 < words.Count) && ((words[index + 1] is "CASCADE" or "SET") || ((words[index + 1] == "NO") && (index + 2 < words.Count) && (words[index + 2] == "ACTION")));

    private static bool IsRowChange(List<string> words, int index) =>
        (words[index] == "DELETE") || ((words[index] == "UPDATE") && ((index + 1 == words.Count) || (words[index + 1] != "STATISTICS")));

    private static bool HasWhere(List<string> words, int start)
    {
        var depth = 0;
        var caseDepth = 0;
        for (var i = start; (i < words.Count) && (depth >= 0); i++)
        {
            switch (words[i])
            {
                case "(":
                    depth++;
                    break;
                case ")":
                    depth--;
                    break;
                case "CASE" when depth == 0:
                    caseDepth++;
                    break;
                case "END" when (depth == 0) && (caseDepth > 0):
                    caseDepth--;
                    break;
                case "WHERE" when depth == 0:
                    return true;
                case ";":
                    return false;
                case var word when (depth == 0) && (caseDepth == 0) && StatementKeywords.Contains(word):
                    return false;
            }
        }

        return false;
    }
}
