namespace BeaverKnife.ExecuteSql.Core.Syntax;

public static class SqlScanner
{
    private const string LineComment = "--";

    private const string CommentStart = "/*";

    private const string CommentEnd = "*/";

    public static IEnumerable<SqlToken> Scan(string source, SqlSyntax syntax)
    {
        var index = 0;
        var isLineStart = true;
        while (index < source.Length)
        {
            var c = source[index];
            var kinds = syntax.GetKinds(c);
            if ((kinds & SqlCharKinds.Space) != 0)
            {
                isLineStart |= c is '\r' or '\n';
                index++;
                continue;
            }

            var end = c is '-' or '/' ? SkipComment(source, index, syntax) : index;
            if (end == index)
            {
                (var kind, end) = Read(source, index, kinds, syntax);
                yield return new SqlToken(kind, index, end) { IsLineStart = isLineStart };
                isLineStart = false;
            }

            index = end;
        }
    }

    private static int SkipComment(string source, int start, SqlSyntax syntax)
    {
        var text = source.AsSpan(start);
        if (text.StartsWith(LineComment, StringComparison.Ordinal))
        {
            var length = text.IndexOfAny(syntax.LineCommentEnds);
            return length < 0 ? source.Length : start + length;
        }

        return text.StartsWith(CommentStart, StringComparison.Ordinal) ? SkipBlockComment(source, start + CommentStart.Length, syntax.HasNestedComments) : start;
    }

    private static int SkipBlockComment(string source, int start, bool isNested)
    {
        var index = start;
        var depth = 1;
        while (depth > 0)
        {
            var text = source.AsSpan(index);
            var length = text.IndexOf(CommentEnd, StringComparison.Ordinal);
            if (length < 0)
            {
                return source.Length;
            }

            var inner = isNested ? text[..(length + 1)].IndexOf(CommentStart, StringComparison.Ordinal) : -1;
            depth += inner < 0 ? -1 : 1;
            index += inner < 0 ? length + CommentEnd.Length : inner + CommentStart.Length;
        }

        return index;
    }

    private static (SqlTokenKind Kind, int End) Read(string source, int start, SqlCharKinds kinds, SqlSyntax syntax)
    {
        var next = start + 1;
        if ((kinds & SqlCharKinds.Name) != 0)
        {
            return (SqlTokenKind.Word, SkipName(source, next, syntax));
        }

        if ((kinds & SqlCharKinds.Digit) != 0)
        {
            return (SqlTokenKind.Number, SkipNumber(source, start));
        }

        var c = source[start];
        if ((kinds & SqlCharKinds.NameQuote) != 0)
        {
            return (SqlTokenKind.Name, SkipQuoted(source, next, c == '[' ? ']' : c));
        }

        if ((kinds & SqlCharKinds.VariablePrefix) != 0)
        {
            return ReadVariable(source, next, syntax);
        }

        return c switch
        {
            ';' => (SqlTokenKind.Semicolon, next),
            '(' => (SqlTokenKind.OpenParenthesis, next),
            ')' => (SqlTokenKind.CloseParenthesis, next),
            '\'' => (SqlTokenKind.StringLiteral, SkipQuoted(source, next, c)),
            _ => (SqlTokenKind.Operator, next)
        };
    }

    private static (SqlTokenKind Kind, int End) ReadVariable(string source, int nameStart, SqlSyntax syntax)
    {
        var end = SkipName(source, nameStart, syntax);
        return ((end == nameStart) && (source[nameStart - 1] != '?') ? SqlTokenKind.Operator : SqlTokenKind.Variable, end);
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

    private static int SkipName(string source, int start, SqlSyntax syntax) => start + syntax.GetNameLength(source.AsSpan(start));

    private static int SkipNumber(string source, int start)
    {
        var index = start + 1;
        if ((source[start] == '0') && (index < source.Length) && (source[index] is 'x' or 'X'))
        {
            return SkipHexDigits(source, index + 1);
        }

        index = SkipDigits(source, index);
        if ((index < source.Length) && (source[index] == '.'))
        {
            index = SkipDigits(source, index + 1);
        }

        if ((index < source.Length) && (source[index] is 'e' or 'E'))
        {
            index++;
            index = SkipDigits(source, (index < source.Length) && (source[index] is '+' or '-') ? index + 1 : index);
        }

        return index;
    }

    private static int SkipDigits(string source, int start)
    {
        var index = start;
        while ((index < source.Length) && Char.IsAsciiDigit(source[index]))
        {
            index++;
        }

        return index;
    }

    private static int SkipHexDigits(string source, int start)
    {
        var index = start;
        while ((index < source.Length) && Char.IsAsciiHexDigit(source[index]))
        {
            index++;
        }

        return index;
    }
}
