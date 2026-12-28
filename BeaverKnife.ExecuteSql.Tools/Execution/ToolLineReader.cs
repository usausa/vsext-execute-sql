namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Syntax;

internal static class ToolLineReader
{
    private const string Spaces = " \t";

    private const string Digits = "0123456789";

    private const string BatchSeparator = "GO";

    private const string DelimiterCommand = "DELIMITER";

    private const string ShellCommand = "!!";

    public static (int Offset, string Command)? Find(string sql, IReadOnlyList<ExecutionUnit> units, SqlSyntax syntax)
    {
        foreach (var unit in units)
        {
            if (Find(sql, unit, syntax) is { } line)
            {
                return line;
            }
        }

        return null;
    }

    private static (int Offset, string Command)? Find(string sql, ExecutionUnit unit, SqlSyntax syntax)
    {
        var isStatementStart = true;
        foreach (var token in SqlScanner.Scan(sql, unit.Start, syntax))
        {
            if (token.Start >= unit.End)
            {
                break;
            }

            if (token.IsLineStart)
            {
                var length = GetCommandLength(sql, token, isStatementStart);
                if (length > 0)
                {
                    return (token.Start, sql.Substring(token.Start, length));
                }
            }

            isStatementStart = token.Kind == SqlTokenKind.Semicolon;
        }

        return null;
    }

    private static int GetCommandLength(string sql, SqlToken token, bool isStatementStart)
    {
        var line = GetLine(sql, token.Start);
        if (line[0] == '\\')
        {
            return IsSymbolCommand(line) ? 2 : GetNameLength(line);
        }

        if (token.IsWord(sql, BatchSeparator) && IsLineBreak(sql, token.Start - 1) && IsBlank(line[BatchSeparator.Length..]))
        {
            return BatchSeparator.Length;
        }

        if (!isStatementStart)
        {
            return 0;
        }

        return line[0] switch
        {
            '.' or ':' => GetNameLength(line),
            '!' when line.StartsWith(ShellCommand, StringComparison.Ordinal) => ShellCommand.Length,
            _ when token.IsWord(sql, DelimiterCommand) => DelimiterCommand.Length,
            _ => 0
        };
    }

    private static bool IsSymbolCommand(ReadOnlySpan<char> line) => (line.Length > 1) && (line[1] is '.' or '!') && ((line.Length == 2) || Spaces.Contains(line[2], StringComparison.Ordinal));

    private static ReadOnlySpan<char> GetLine(string sql, int start)
    {
        var text = sql.AsSpan(start);
        var length = text.IndexOfAny('\r', '\n');
        return length < 0 ? text : text[..length];
    }

    private static int GetNameLength(ReadOnlySpan<char> line)
    {
        var length = 1;
        while ((length < line.Length) && Char.IsAsciiLetter(line[length]))
        {
            length++;
        }

        return length > 1 ? length : 0;
    }

    private static bool IsLineBreak(string sql, int index) => (index < 0) || (sql[index] is '\r' or '\n');

    private static bool IsBlank(ReadOnlySpan<char> text)
    {
        var rest = text.TrimStart(Spaces).TrimStart(Digits).TrimStart(Spaces);
        return rest.IsEmpty || rest.StartsWith("--", StringComparison.Ordinal) || rest.StartsWith("/*", StringComparison.Ordinal);
    }
}
