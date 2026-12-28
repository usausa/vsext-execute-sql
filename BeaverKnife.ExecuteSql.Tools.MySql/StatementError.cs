namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using MySqlConnector;

internal static partial class StatementError
{
    private const string Spaces = " \t\n\v\f\r";

    private const int NearMaxBytes = 80;

    private const int BrokenMaxLength = 2;

    [GeneratedRegex(@"'(?<near>.*)'[^'0-9]*(?<line>[0-9]+)[^0-9]*$", RegexOptions.Singleline)]
    private static partial Regex Position { get; }

    public static ErrorEvent? FindUnsupported(ExecutionUnit unit)
    {
        var text = unit.Text;
        if (text.Contains('?', StringComparison.Ordinal))
        {
            foreach (var token in SqlScanner.Scan(text, SqlSyntax.MySql))
            {
                if (token.IsWord(text, "?"))
                {
                    return unit.CreateError(null, "The parameter '?' has no value.", token.Start);
                }
            }
        }

        return null;
    }

    public static ErrorEvent Create(ExecutionUnit unit, MySqlException exception)
    {
        var code = GetCode(exception);
        return (exception.ErrorCode == MySqlErrorCode.ParseError) && (FindOffset(unit.Text, exception.Message) is { } offset)
            ? unit.CreateError(code, exception.Message, offset)
            : unit.CreateError(code, exception.Message);
    }

    public static string GetCode(MySqlException exception) => exception.Number.ToString(CultureInfo.InvariantCulture);

    internal static int? FindOffset(string text, string message)
    {
        if (Position.Match(message) is not { Success: true } match)
        {
            return null;
        }

        var source = String.Concat(text.EnumerateRunes().Select(static x => x.IsBmp ? x.ToString() : "?")).TrimEnd([.. Spaces, ';']);
        var index = FindNear(source, match.Groups["near"].Value, Int32.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture));
        return text.EnumerateRunes().Take(index).Sum(static x => x.Utf16SequenceLength);
    }

    private static int FindNear(string source, string near, int line)
    {
        if ((Encoding.UTF8.GetByteCount(near) < NearMaxBytes - BrokenMaxLength) && source.EndsWith(near, StringComparison.Ordinal))
        {
            return source.Length - near.Length;
        }

        var start = FindLine(source, line);
        for (var i = 0; (i <= BrokenMaxLength) && (i < near.Length); i++)
        {
            var index = source.IndexOf(near[..^i], start, StringComparison.Ordinal);
            if (index >= 0)
            {
                return index;
            }
        }

        return start;
    }

    private static int FindLine(string source, int line)
    {
        var start = source.Length - source.TrimStart([.. Spaces]).Length;
        for (var i = 1; i < line; i++)
        {
            start = source.IndexOf('\n', start) + 1;
        }

        return start;
    }
}
