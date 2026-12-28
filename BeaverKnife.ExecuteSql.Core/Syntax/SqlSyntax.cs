namespace BeaverKnife.ExecuteSql.Core.Syntax;

using System.Buffers;

public sealed class SqlSyntax
{
    private const string BasicSpaces = "\t\n\v\f\r \uFEFF";

    private const string PlainSpaces = "\t\n\v\f\r ";

    private const string SqlServerSpaces =
        "\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\t\n\v\f\r\u000E\u000F\u0010\u0011\u0012\u0013\u0014\u0015\u0016\u0017\u0018\u0019\u001A\u001B\u001C\u001D\u001E\u001F " +
        "\u0085\u00A0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200A\u200B\u2028\u2029\u202F\u205F\u3000\uFEFF";

    private const string SqlServerCurrencies =
        "\u00A2\u00A3\u00A4\u00A5\u09F2\u09F3\u0E3F\u17DB\u20A0\u20A1\u20A2\u20A3\u20A4\u20A5\u20A6\u20A7\u20A8\u20A9\u20AA\u20AB\u20AC\u20AD\u20AE\u20AF\u20B0\u20B1\uFDFC\uFE69\uFF04\uFFE0\uFFE1\uFFE5\uFFE6";

    private const int AsciiCount = 128;

    public static SqlSyntax Sqlite { get; } = new(BasicSpaces, string.Empty, "\"`[", "?@:$#", string.Empty)
    {
        LineCommentEnds = "\n"
    };

    public static SqlSyntax SqlServer { get; } = new(SqlServerSpaces, SqlServerCurrencies, "\"[", "@#", string.Empty)
    {
        LineCommentEnds = "\r\n",
        HasNestedComments = true
    };

    public static SqlSyntax Postgres { get; } = new(PlainSpaces, string.Empty, "\"", string.Empty, "eE$")
    {
        LineCommentEnds = "\r\n",
        HasNestedComments = true
    };

    public static SqlSyntax MySql { get; } = new(PlainSpaces, string.Empty, "`", "@", "'\"$0123456789", "-/#*")
    {
        LineCommentEnds = "\n",
        HasSpacedLineComments = true,
        HasExecutableComments = true,
        HasDigitNames = true,
        HasEscapedStrings = true
    };

    private readonly SqlCharKinds[] asciiKinds = new SqlCharKinds[AsciiCount];

    private readonly SearchValues<char> spaces;

    private readonly SearchValues<char> currencies;

    private SqlSyntax(string spaces, string currencies, string nameQuotes, string variablePrefixes, string prefixes, string commentMarks = "-/")
    {
        this.spaces = SearchValues.Create(spaces);
        this.currencies = SearchValues.Create(currencies);
        for (var c = '\0'; c < AsciiCount; c++)
        {
            asciiKinds[c] =
                (spaces.Contains(c, StringComparison.Ordinal) ? SqlCharKinds.Space : 0) |
                (nameQuotes.Contains(c, StringComparison.Ordinal) ? SqlCharKinds.NameQuote : 0) |
                (variablePrefixes.Contains(c, StringComparison.Ordinal) ? SqlCharKinds.VariablePrefix : 0) |
                (prefixes.Contains(c, StringComparison.Ordinal) ? SqlCharKinds.Prefix : 0) |
                (commentMarks.Contains(c, StringComparison.Ordinal) ? SqlCharKinds.CommentMark : 0) |
                ((Char.IsAsciiLetter(c) || (c == '_')) && !prefixes.Contains(c, StringComparison.Ordinal) ? SqlCharKinds.Name : 0) |
                (Char.IsAsciiLetterOrDigit(c) || (c is '_' or '$') ? SqlCharKinds.NamePart : 0) |
                (Char.IsAsciiDigit(c) && !prefixes.Contains(c, StringComparison.Ordinal) ? SqlCharKinds.Digit : 0);
        }
    }

    public required string LineCommentEnds { get; init; }

    public bool HasNestedComments { get; init; }

    public bool HasSpacedLineComments { get; init; }

    public bool HasExecutableComments { get; init; }

    public bool HasDigitNames { get; init; }

    public bool HasEscapedStrings { get; init; }

    public SqlCharKinds GetKinds(char c)
    {
        var kinds = asciiKinds;
        return c < kinds.Length ? kinds[c] : GetNonAsciiKinds(c);
    }

    public int GetNameLength(ReadOnlySpan<char> text)
    {
        var kinds = asciiKinds;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var isNamePart = c < kinds.Length ? (kinds[c] & SqlCharKinds.NamePart) != 0 : IsLetterRange(c) || ((GetNonAsciiKinds(c) & SqlCharKinds.NamePart) != 0);
            if (!isNamePart)
            {
                return i;
            }
        }

        return text.Length;
    }

    private SqlCharKinds GetNonAsciiKinds(char c)
    {
        if (!IsLetterRange(c))
        {
            if (spaces.Contains(c))
            {
                return SqlCharKinds.Space;
            }

            if (currencies.Contains(c))
            {
                return SqlCharKinds.None;
            }
        }

        return SqlCharKinds.Name | SqlCharKinds.NamePart;
    }

    private static bool IsLetterRange(char c) => c is > '\u3000' and < '\uFDFC';
}
