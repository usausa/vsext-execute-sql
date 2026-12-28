namespace BeaverKnife.ExecuteSql.Core.Syntax;

public static class SqlScanner
{
    private const string LineComment = "--";

    private const string CommentStart = "/*";

    private const string CommentEnd = "*/";

    private const string ExecutableCommentStart = "/*!";

    private const int VersionMinLength = 5;

    private const int VersionMaxLength = 6;

    public static IEnumerable<SqlToken> Scan(string source, SqlSyntax syntax) => Scan(source, 0, syntax);

    public static IEnumerable<SqlToken> Scan(string source, int start, SqlSyntax syntax)
    {
        var index = start;
        var isLineStart = (start == 0) || (source[start - 1] is '\r' or '\n');
        var isExecutable = false;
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

            var end = index;
            if ((kinds & SqlCharKinds.CommentMark) != 0)
            {
                end = SkipComment(source, index, syntax);
                if (end > index)
                {
                    index = end;
                    continue;
                }

                end = SkipExecutableMark(source, index, isExecutable, syntax);
                isExecutable = end > index ? c == '/' : isExecutable;
            }

            (var kind, end) = end > index ? (SqlTokenKind.Operator, end) : Read(source, index, kinds, syntax);
            yield return new SqlToken(kind, index, end) { IsLineStart = isLineStart };
            isLineStart = false;
            index = end;
        }
    }

    private static int SkipComment(string source, int start, SqlSyntax syntax)
    {
        var text = source.AsSpan(start);
        if (IsLineComment(text, syntax))
        {
            var length = text.IndexOfAny(syntax.LineCommentEnds);
            return length < 0 ? source.Length : start + length;
        }

        return text.StartsWith(CommentStart, StringComparison.Ordinal) && !IsExecutableComment(text, syntax) ? SkipBlockComment(source, start + CommentStart.Length, syntax.HasNestedComments) : start;
    }

    private static bool IsLineComment(ReadOnlySpan<char> text, SqlSyntax syntax) =>
        (text[0] == '#') ||
        (text.StartsWith(LineComment, StringComparison.Ordinal) && (!syntax.HasSpacedLineComments || (text.Length == LineComment.Length) || (text[LineComment.Length] is <= ' ' or '\u007F')));

    private static bool IsExecutableComment(ReadOnlySpan<char> text, SqlSyntax syntax) => syntax.HasExecutableComments && text.StartsWith(ExecutableCommentStart, StringComparison.Ordinal);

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

    private static int SkipExecutableMark(string source, int start, bool isExecutable, SqlSyntax syntax)
    {
        var text = source.AsSpan(start);
        if (IsExecutableComment(text, syntax))
        {
            var version = start + ExecutableCommentStart.Length;
            var length = Math.Min(SkipDigits(source, version) - version, VersionMaxLength);
            return length < VersionMinLength ? version : version + length;
        }

        return isExecutable && text.StartsWith(CommentEnd, StringComparison.Ordinal) ? start + CommentEnd.Length : start;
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
            '\'' when !syntax.HasEscapedStrings => (SqlTokenKind.StringLiteral, SkipQuoted(source, next, c)),
            _ when (kinds & SqlCharKinds.Prefix) != 0 => ReadPrefixed(source, start, syntax),
            _ => (SqlTokenKind.Operator, next)
        };
    }

    private static (SqlTokenKind Kind, int End) ReadPrefixed(string source, int start, SqlSyntax syntax)
    {
        var c = source[start];
        var next = start + 1;
        if (c == '$')
        {
            return ReadDollar(source, start, syntax);
        }

        if (c is '\'' or '"')
        {
            return (SqlTokenKind.StringLiteral, SkipEscaped(source, next, c));
        }

        if (Char.IsAsciiDigit(c) && IsNumber(source, start, syntax))
        {
            return (SqlTokenKind.Number, SkipNumber(source, start));
        }

        return (next < source.Length) && (source[next] == '\'') ? (SqlTokenKind.StringLiteral, SkipContinuedStrings(source, next + 1)) : (SqlTokenKind.Word, SkipName(source, next, syntax));
    }

    private static int SkipContinuedStrings(string source, int start)
    {
        var next = start;
        while (true)
        {
            var end = SkipEscaped(source, next, '\'');
            next = FindContinuedString(source, end);
            if (next < 0)
            {
                return end;
            }
        }
    }

    private static int SkipEscaped(string source, int start, char quote)
    {
        var index = start;
        while (index < source.Length)
        {
            var length = source.AsSpan(index).IndexOfAny(quote, '\\');
            if (length < 0)
            {
                break;
            }

            index += length;
            if ((source[index] != '\\') && ((index + 1 == source.Length) || (source[index + 1] != quote)))
            {
                return index + 1;
            }

            index += 2;
        }

        return source.Length;
    }

    private static int FindContinuedString(string source, int start)
    {
        var index = start;
        var hasLineBreak = false;
        while (index < source.Length)
        {
            var text = source.AsSpan(index);
            if (text.StartsWith(LineComment, StringComparison.Ordinal))
            {
                var length = text.IndexOfAny('\r', '\n');
                index = length < 0 ? source.Length : index + length;
                continue;
            }

            if (text[0] is not (' ' or '\t' or '\v' or '\f' or '\r' or '\n'))
            {
                return hasLineBreak && (text[0] == '\'') ? index + 1 : -1;
            }

            hasLineBreak |= text[0] is '\r' or '\n';
            index++;
        }

        return -1;
    }

    private static (SqlTokenKind Kind, int End) ReadDollar(string source, int start, SqlSyntax syntax)
    {
        var text = source.AsSpan(start + 1);
        if (!syntax.HasDigitNames && !text.IsEmpty && Char.IsAsciiDigit(text[0]))
        {
            return (SqlTokenKind.Variable, SkipDigits(source, start + 1));
        }

        var length = text[..syntax.GetNameLength(text)].IndexOf('$');
        if (length < 0)
        {
            return syntax.HasDigitNames ? (SqlTokenKind.Word, SkipName(source, start, syntax)) : (SqlTokenKind.Operator, start + 1);
        }

        var tag = source.AsSpan(start, length + 2);
        var bodyStart = start + tag.Length;
        var bodyLength = source.AsSpan(bodyStart).IndexOf(tag, StringComparison.Ordinal);
        return (SqlTokenKind.StringLiteral, bodyLength < 0 ? source.Length : bodyStart + bodyLength + tag.Length);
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

    private static bool IsNumber(string source, int start, SqlSyntax syntax)
    {
        var end = SkipName(source, start, syntax);
        var text = source.AsSpan(start, end - start);
        if (text.StartsWith("0x", StringComparison.Ordinal))
        {
            return (text.Length > 2) && (SkipHexDigits(source, start + 2) == end);
        }

        var length = SkipDigits(source, start) - start;
        if (length == text.Length)
        {
            return true;
        }

        if (text[length] is not ('e' or 'E'))
        {
            return false;
        }

        var exponent = source.AsSpan(start + length + 1);
        return ((exponent.Length > 0) && Char.IsAsciiDigit(exponent[0])) || ((exponent.Length > 1) && (exponent[0] is '+' or '-') && Char.IsAsciiDigit(exponent[1]));
    }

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
