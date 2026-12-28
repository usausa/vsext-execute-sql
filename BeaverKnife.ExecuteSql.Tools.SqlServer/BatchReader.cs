namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class BatchReader
{
    private const string Separator = "GO";

    private const string Spaces = " \t";

    private const string LineBreaks = "\r\n";

    public static IReadOnlyList<ExecutionUnit> Read(string sql)
    {
        var units = new List<ExecutionUnit>();
        var tokens = SqlScanner.Scan(sql, SqlSyntax.SqlServer).ToList();
        var start = 0;
        var first = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (FindSeparator(sql, tokens, i) is var (lineStart, count, length))
            {
                AddUnit(units, sql, start, lineStart, tokens[first].Start, count);
                i += length - 1;
                first = i + 1;
                start = FindNextLine(sql, tokens[i].End);
            }
        }

        if (first < tokens.Count)
        {
            AddUnit(units, sql, start, sql.Length, tokens[first].Start, 1);
        }

        return units;
    }

    private static (int LineStart, int Count, int Length)? FindSeparator(string sql, List<SqlToken> tokens, int index)
    {
        if (!tokens[index].IsLineStart || !tokens[index].IsWord(sql, Separator))
        {
            return null;
        }

        var lineStart = sql.AsSpan(0, tokens[index].Start).TrimEnd(Spaces).Length;
        if ((lineStart > 0) && !LineBreaks.Contains(sql[lineStart - 1], StringComparison.Ordinal))
        {
            return null;
        }

        var next = index + 1;
        var count = 1;
        if ((next < tokens.Count) && !tokens[next].IsLineStart && (tokens[next].Kind == SqlTokenKind.Number))
        {
            if (!TryReadCount(sql.AsSpan(tokens[next].Start, tokens[next].End - tokens[next].Start), out count))
            {
                return null;
            }

            next++;
        }

        return (next == tokens.Count) || tokens[next].IsLineStart ? (lineStart, count, next - index) : null;
    }

    private static bool TryReadCount(ReadOnlySpan<char> text, out int count)
    {
        count = Int32.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : Int32.MaxValue;
        return !text.ContainsAnyExceptInRange('0', '9');
    }

    private static void AddUnit(List<ExecutionUnit> units, string sql, int start, int end, int codeStart, int count)
    {
        if ((codeStart < end) && (count > 0))
        {
            units.Add(new ExecutionUnit(sql, start, end) { CodeStart = codeStart, Count = count });
        }
    }

    private static int FindNextLine(string sql, int start)
    {
        var line = sql.AsSpan(start);
        var length = line.IndexOf('\n') + 1;
        line = length == 0 ? line : line[..length];
        return line.IsWhiteSpace() || line.TrimStart(Spaces).StartsWith("--", StringComparison.Ordinal) ? start + line.Length : start;
    }
}
