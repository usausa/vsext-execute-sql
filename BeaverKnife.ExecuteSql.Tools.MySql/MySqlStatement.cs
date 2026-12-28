namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal sealed class MySqlStatement
{
    private static readonly HashSet<string> ReadKeywords =
    [
        "SELECT", "VALUES", "TABLE", "SHOW", "EXPLAIN", "DESCRIBE", "DESC", "HELP", "DO", "SET", "USE", "BEGIN", "START", "COMMIT", "ROLLBACK", "SAVEPOINT", "RELEASE", "DEALLOCATE"
    ];

    private static readonly HashSet<string> ChangeKeywords = ["INSERT", "UPDATE", "DELETE", "REPLACE", "TRUNCATE", "CREATE", "ALTER", "DROP", "RENAME", "CALL", "LOAD"];

    private readonly string text;

    private readonly List<SqlToken> code = [];

    private readonly List<int> comments = [];

    public MySqlStatement(string text, IReadOnlyList<SqlToken> tokens)
    {
        this.text = text;
        var comment = 0;
        var count = 0;
        foreach (var token in tokens)
        {
            if (token.IsCommentMark)
            {
                comment = text[token.Start] == '/' ? ++count : 0;
                continue;
            }

            code.Add(token);
            comments.Add(comment);
        }
    }

    public IReadOnlyList<StatementChange> FindChanges()
    {
        var changes = new List<StatementChange>();
        var mains = new HashSet<int>();
        var last = -1;
        for (var i = 0; i < code.Count; i++)
        {
            if ((code[i].Kind != SqlTokenKind.Word) || ((i > 0) && (comments[i] > 0) && (comments[i] == comments[i - 1]) && (code[i - 1].Kind != SqlTokenKind.OpenParenthesis)))
            {
                continue;
            }

            var main = StatementReader.FindMain(text, code, i);
            if (mains.Add(main) && IsChange(main) && ((changes.Count == 0) || ChangeKeywords.Contains(GetWord(main))))
            {
                changes.Add(new StatementChange(GetWord(main), (GetWord(main) is "UPDATE" or "DELETE") && !HasWhere(main)));
            }

            last = main;
            if (comments[i] == 0)
            {
                break;
            }
        }

        if ((last >= 0) && !IsExplain(last) && !MySqlTokens.IsRoutine(text, code))
        {
            AddParts(changes);
        }

        return changes;
    }

    private bool IsChange(int main) => GetWord(main) switch
    {
        "START" => !IsWord(main + 1, "TRANSACTION") || IsReadWrite(main),
        "SET" => IsWord(main + 1, "PASSWORD") || (IsWord(main + 1, "DEFAULT") && IsWord(main + 2, "ROLE")) || IsReadWrite(main) || HasServerVariable(main),
        var keyword => !ReadKeywords.Contains(keyword)
    };

    private bool IsReadWrite(int main)
    {
        for (var i = main + 1; i < code.Count; i++)
        {
            if ((IsWord(i, "READ") && IsWord(i + 1, "WRITE")) || text.AsSpan(code[i].Start, code[i].End - code[i].Start).Contains("transaction_read_only", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasServerVariable(int main)
    {
        var depth = 0;
        for (var i = main + 1; i < code.Count; i++)
        {
            depth += GetDepthChange(i);
            if ((depth == 0) && ((i == main + 1) || code[i - 1].IsWord(text, ",")) && IsServerScope(code[i].IsWord(text, "@") ? i + 1 : i))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsServerScope(int index) =>
        (index < code.Count) && (text.AsSpan(code[index].Start, code[index].End - code[index].Start).TrimStart('@').ToString().ToUpperInvariant() is "GLOBAL" or "PERSIST" or "PERSIST_ONLY");

    private bool HasWhere(int main)
    {
        var depth = 0;
        var commentDepth = 0;
        for (var i = main + 1; i < code.Count; i++)
        {
            if ((comments[i] != comments[i - 1]) && (commentDepth != 0))
            {
                return false;
            }

            if ((comments[i] > 0) && (comments[i] != comments[main]))
            {
                commentDepth += GetDepthChange(i);
                continue;
            }

            depth += GetDepthChange(i);
            if ((depth == 0) && IsWord(i, "WHERE") && !code[i - 1].IsWord(text, "."))
            {
                return true;
            }
        }

        return false;
    }

    private int GetDepthChange(int index) => code[index].Kind switch
    {
        SqlTokenKind.OpenParenthesis => 1,
        SqlTokenKind.CloseParenthesis => -1,
        _ => 0
    };

    private bool IsExplain(int main) => GetWord(main) is "EXPLAIN" or "DESCRIBE" or "DESC";

    private void AddParts(List<StatementChange> changes)
    {
        for (var i = 1; i < code.Count; i++)
        {
            if (IsWord(i, "OUTFILE") || (IsWord(i, "DUMPFILE") && (i + 1 < code.Count) && (code[i + 1].Kind == SqlTokenKind.StringLiteral)))
            {
                changes.Add(new StatementChange("INTO", false));
            }
            else if (IsWord(i, "UPDATE") && IsWord(i - 1, "FOR"))
            {
                changes.Add(new StatementChange("FOR UPDATE", false));
            }
        }
    }

    private bool IsWord(int index, string word) => MySqlTokens.IsWord(text, code, index, word);

    private string GetWord(int index) => MySqlTokens.GetWord(text, code[index]);
}
