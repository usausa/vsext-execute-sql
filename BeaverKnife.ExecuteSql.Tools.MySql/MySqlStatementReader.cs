namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class MySqlStatementReader
{
    private const string DefaultDelimiter = ";";

    private const string DelimiterCommand = "DELIMITER";

    private const string Quotes = "'\"`";

    private const string Spaces = " \t";

    public static IReadOnlyList<ExecutionUnit> Read(string sql)
    {
        var units = new List<ExecutionUnit>();
        var tokens = new List<SqlToken>();
        var boundary = new RoutineBoundary();
        var delimiter = DefaultDelimiter;
        var start = 0;
        var next = 0;
        while (next < sql.Length)
        {
            var scanStart = next;
            next = sql.Length;
            foreach (var token in SqlScanner.Scan(sql, scanStart, SqlSyntax.MySql))
            {
                if ((tokens.Count == 0) && (ReadDelimiter(sql, token) is { } command))
                {
                    delimiter = command.Text;
                    start = command.End;
                    next = command.End;
                    break;
                }

                var end = FindDelimiter(sql, token, delimiter);
                if (end >= 0)
                {
                    if (end > token.Start)
                    {
                        tokens.Add(token with { End = end });
                    }

                    StatementReader.AddUnit(units, sql, start, tokens);
                    tokens.Clear();
                    start = end + delimiter.Length;
                    next = start;
                    break;
                }

                tokens.Add(token);
                if ((token.Kind == SqlTokenKind.Semicolon) && IsEnd(sql, tokens, delimiter, boundary))
                {
                    StatementReader.AddUnit(units, sql, start, tokens);
                    tokens.Clear();
                    start = token.End;
                }
            }
        }

        StatementReader.AddUnit(units, sql, start, tokens);
        return units;
    }

    private static (string Text, int End)? ReadDelimiter(string sql, SqlToken token)
    {
        if (!token.IsWord(sql, DelimiterCommand))
        {
            return null;
        }

        var text = sql.AsSpan(token.End);
        var length = text.IndexOfAny('\r', '\n');
        var line = length < 0 ? text : text[..length];
        var argument = line.TrimStart(Spaces);
        var isQuoted = !argument.IsEmpty && Quotes.Contains(argument[0], StringComparison.Ordinal);
        var rest = isQuoted ? argument[1..] : argument;
        var end = isQuoted ? rest.IndexOf(argument[0]) : rest.IndexOfAny(Spaces);
        var delimiter = (end < 0 ? rest : rest[..end]).ToString();
        return IsDelimiter(delimiter) ? (delimiter, token.End + line.Length) : null;
    }

    private static bool IsDelimiter(string text) =>
        !text.Contains('\\', StringComparison.Ordinal) && SqlScanner.Scan(text, SqlSyntax.MySql).Take(1).Any(static x => x.Start == 0);

    private static int FindDelimiter(string sql, SqlToken token, string delimiter)
    {
        if (delimiter == DefaultDelimiter)
        {
            return -1;
        }

        var length = token.Kind is SqlTokenKind.StringLiteral or SqlTokenKind.Name ? 1 : token.End - token.Start;
        var text = sql.AsSpan(token.Start, Math.Min(length + delimiter.Length - 1, sql.Length - token.Start));
        var index = text.IndexOf(delimiter, StringComparison.Ordinal);
        return index < 0 ? -1 : token.Start + index;
    }

    private static bool IsEnd(string sql, List<SqlToken> tokens, string delimiter, RoutineBoundary boundary) =>
        delimiter == DefaultDelimiter ? boundary.IsEnd(sql, tokens) : !MySqlTokens.IsRoutine(sql, tokens);
}
