namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;

internal sealed class RoutineBoundary
{
    private readonly List<SqlToken> code = [];

    private readonly Stack<bool> blocks = [];

    private int position;

    private int parenthesisDepth;

    private bool isHeader = true;

    public bool IsOpen => blocks.Count > 0;

    public bool IsEnd(string sql, IReadOnlyList<SqlToken> tokens)
    {
        if (!MySqlTokens.IsRoutine(sql, tokens))
        {
            return true;
        }

        var start = code.Count;
        for (; position < tokens.Count; position++)
        {
            if (!tokens[position].IsCommentMark)
            {
                code.Add(tokens[position]);
            }
        }

        for (var i = start; i < code.Count; i++)
        {
            Read(sql, i);
        }

        parenthesisDepth = 0;
        isHeader = false;
        if (IsOpen)
        {
            return false;
        }

        Reset();
        return true;
    }

    public void Reset()
    {
        code.Clear();
        blocks.Clear();
        position = 0;
        isHeader = true;
    }

    private void Read(string sql, int index)
    {
        switch (code[index].Kind)
        {
            case SqlTokenKind.OpenParenthesis:
                parenthesisDepth++;
                break;
            case SqlTokenKind.CloseParenthesis when parenthesisDepth > 0:
                parenthesisDepth--;
                break;
            case SqlTokenKind.Word when parenthesisDepth == 0:
                ReadWord(sql, index, MySqlTokens.GetWord(sql, code[index]));
                break;
        }
    }

    private void ReadWord(string sql, int index, string word)
    {
        var isExpression = IsOpen && blocks.Peek();
        switch (word)
        {
            case "BEGIN" or "IF" or "LOOP" or "WHILE" or "REPEAT" when !isExpression && IsStatementStart(sql, index):
                OpenBlock(false);
                break;
            case "CASE" when !IsPrevious(sql, index, "END"):
                OpenBlock(isExpression || !IsStatementStart(sql, index));
                break;
            case "END" when IsOpen && (isExpression || IsBodyStart(sql, index) || MySqlTokens.IsWord(sql, code, index + 1, "REPEAT")):
                blocks.Pop();
                break;
            case "CREATE" or "ALTER" or "DROP" when index > 0:
                isHeader = false;
                break;
            case "HANDLER" when IsPrevious(sql, index, "CONTINUE", "EXIT", "UNDO"):
                isHeader = true;
                break;
            case "SELECT" or "INSERT" or "UPDATE" or "DELETE" or "REPLACE" or "SET" or "CALL" or "RETURN" or "WITH" when !IsPrevious(sql, index, "BEFORE", "AFTER", "CHARACTER", "CHAR"):
                isHeader = false;
                break;
        }
    }

    private void OpenBlock(bool isExpression)
    {
        blocks.Push(isExpression);
        isHeader = false;
    }

    private bool IsStatementStart(string sql, int index) => isHeader ? IsHeaderEnd(sql, index) : IsBodyStart(sql, index);

    private bool IsHeaderEnd(string sql, int index) => code[index - 1].Kind switch
    {
        SqlTokenKind.Operator => MySqlTokens.IsSymbol(sql, code, index - 1, ":"),
        SqlTokenKind.Word => !IsPrevious(sql, index, "PROCEDURE", "FUNCTION", "TRIGGER", "EVENT", "EXISTS", "ON", "FOLLOWS", "PRECEDES", "FOR"),
        _ => true
    };

    private bool IsBodyStart(string sql, int index) =>
        (code[index - 1].Kind == SqlTokenKind.Semicolon) ||
        MySqlTokens.IsSymbol(sql, code, index - 1, ":") ||
        IsPrevious(sql, index, "BEGIN", "THEN", "ELSE", "LOOP", "REPEAT") ||
        (IsPrevious(sql, index, "DO") && !IsBodyStart(sql, index - 1));

    private bool IsPrevious(string sql, int index, params ReadOnlySpan<string> words)
    {
        foreach (var word in words)
        {
            if (MySqlTokens.IsWord(sql, code, index - 1, word))
            {
                return true;
            }
        }

        return false;
    }
}
