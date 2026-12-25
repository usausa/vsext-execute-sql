namespace BeaverKnife.ExecuteSql.Core.Syntax;

public static class TextPosition
{
    public static (int Line, int Column) ToLineColumn(string source, int offset)
    {
        var line = 1;
        var rest = source.AsSpan(0, offset);
        while (true)
        {
            var index = rest.IndexOfAny('\r', '\n');
            if (index < 0)
            {
                return (line, rest.Length + 1);
            }

            rest = rest[index..];
            rest = rest[(rest.StartsWith("\r\n", StringComparison.Ordinal) ? 2 : 1)..];
            line++;
        }
    }
}
