namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Npgsql;

internal static class StatementError
{
    public static ErrorEvent? FindUnsupported(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens)
    {
        var text = unit.Text;
        var isCopy = PostgresTokens.IsWord(text, tokens, 0, "COPY");
        var hasParameters = PostgresTokens.IsWord(text, tokens, 0, "PREPARE") || PostgresTokens.IsRoutine(text, tokens);
        for (var i = 0; i < tokens.Count; i++)
        {
            if (isCopy && IsStream(text, tokens, i))
            {
                return unit.CreateError(null, $"'{GetText(text, tokens[i])}' of 'COPY' is not supported.", tokens[i].Start);
            }

            if (!hasParameters && (tokens[i].Kind == SqlTokenKind.Variable))
            {
                return unit.CreateError(null, $"The parameter '{GetText(text, tokens[i])}' has no value.", tokens[i].Start);
            }
        }

        return null;
    }

    private static string GetText(string text, SqlToken token) => text[token.Start..token.End];

    private static bool IsStream(string text, IReadOnlyList<SqlToken> tokens, int index) =>
        (PostgresTokens.IsWord(text, tokens, index, "STDIN") && PostgresTokens.IsWord(text, tokens, index - 1, "FROM")) ||
        (PostgresTokens.IsWord(text, tokens, index, "STDOUT") && PostgresTokens.IsWord(text, tokens, index - 1, "TO"));

    public static ErrorEvent Create(ExecutionUnit unit, PostgresException exception, int start)
    {
        var text = FormatText(exception.MessageText, ("DETAIL", exception.Detail), ("HINT", exception.Hint), ("QUERY", exception.InternalQuery), ("CONTEXT", exception.Where));
        return exception.Position > start
            ? unit.CreateError(exception.SqlState, text, FindOffset(unit.Text, exception.Position - start - 1))
            : unit.CreateError(exception.SqlState, text);
    }

    private static int FindOffset(string text, int count)
    {
        var offset = 0;
        for (var i = 0; (i < count) && (offset < text.Length); i++)
        {
            offset += Char.IsSurrogatePair(text, offset) ? 2 : 1;
        }

        return offset;
    }

    public static string FormatText(string text, params ReadOnlySpan<(string Name, string? Value)> details)
    {
        var result = text;
        foreach (var (name, value) in details)
        {
            if (!String.IsNullOrEmpty(value))
            {
                result = $"{result}\n{name}: {value}";
            }
        }

        return result;
    }
}
