namespace BeaverKnife.ExecuteSql.Core.Syntax;

public static class SqlScanner
{
    private const string LineComment = "--";

    private const string CommentStart = "/*";

    private const string CommentEnd = "*/";

    public static IEnumerable<SqlToken> Scan(string source)
    {
        var index = 0;
        var isLineStart = true;
        while (index < source.Length)
        {
            if (IsSpace(source[index]))
            {
                isLineStart |= source[index] is '\r' or '\n';
                index++;
                continue;
            }

            var end = SkipComment(source, index);
            if (end == index)
            {
                (var kind, end) = Read(source, index);
                yield return new SqlToken(kind, index, end) { IsLineStart = isLineStart };
                isLineStart = false;
            }

            index = end;
        }
    }

    private static int SkipComment(string source, int start)
    {
        var text = source.AsSpan(start);
        if (text.StartsWith(LineComment, StringComparison.Ordinal))
        {
            var length = text.IndexOf('\n');
            return length < 0 ? source.Length : start + length;
        }

        if (text.StartsWith(CommentStart, StringComparison.Ordinal))
        {
            var body = start + CommentStart.Length;
            var length = source.AsSpan(body).IndexOf(CommentEnd, StringComparison.Ordinal);
            return length < 0 ? source.Length : body + length + CommentEnd.Length;
        }

        return start;
    }

    private static (SqlTokenKind Kind, int End) Read(string source, int start)
    {
        var c = source[start];
        var next = start + 1;
        return c switch
        {
            ';' => (SqlTokenKind.Semicolon, next),
            '(' => (SqlTokenKind.OpenParenthesis, next),
            ')' => (SqlTokenKind.CloseParenthesis, next),
            '\'' => (SqlTokenKind.StringLiteral, SkipQuoted(source, next, c)),
            '"' or '`' => (SqlTokenKind.Name, SkipQuoted(source, next, c)),
            '[' => (SqlTokenKind.Name, SkipQuoted(source, next, ']')),
            '?' => (SqlTokenKind.Variable, SkipName(source, next)),
            '@' or ':' or '$' or '#' => ReadVariable(source, next),
            _ when IsNameStart(c) => (SqlTokenKind.Word, SkipName(source, next)),
            _ when Char.IsAsciiDigit(c) => (SqlTokenKind.Number, SkipNumber(source, next)),
            _ => (SqlTokenKind.Operator, next)
        };
    }

    private static (SqlTokenKind Kind, int End) ReadVariable(string source, int nameStart)
    {
        var end = SkipName(source, nameStart);
        return (end == nameStart ? SqlTokenKind.Operator : SqlTokenKind.Variable, end);
    }

    private static int SkipQuoted(string source, int start, char close)
    {
        var index = start;
        while (true)
        {
            var length = source.AsSpan(index).IndexOf(close);
            if (length < 0)
            {
                return source.Length;
            }

            index += length + 1;
            if ((index == source.Length) || (source[index] != close))
            {
                return index;
            }

            index++;
        }
    }

    private static int SkipName(string source, int start)
    {
        var index = start;
        while ((index < source.Length) && IsNamePart(source[index]))
        {
            index++;
        }

        return index;
    }

    private static int SkipNumber(string source, int start)
    {
        var index = start;
        while ((index < source.Length) && (IsNamePart(source[index]) || (source[index] == '.')))
        {
            index++;
        }

        return index;
    }

    private static bool IsSpace(char c) => c is ' ' or (>= '\t' and <= '\r') or '\uFEFF';

    private static bool IsNameStart(char c) => Char.IsAsciiLetter(c) || (c is '_' or >= '\u0080');

    private static bool IsNamePart(char c) => IsNameStart(c) || Char.IsAsciiDigit(c) || (c == '$');
}
