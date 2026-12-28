namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal static class BatchError
{
    public static string? GetCode(int number) => number == 0 ? null : number.ToString(CultureInfo.InvariantCulture);

    public static ErrorEvent Create(ExecutionUnit unit, int number, string text, string? procedure, int line)
    {
        var code = GetCode(number);
        if (!String.IsNullOrEmpty(procedure) && !SqlServerChangeFinder.IsModule(unit))
        {
            return unit.CreateError(code, $"{text} (procedure '{procedure}', line {line})");
        }

        return FindLine(unit.Text, line) is { } offset ? unit.CreateError(code, text, offset) with { Column = null } : unit.CreateError(code, text);
    }

    private static int? FindLine(string text, int line)
    {
        if (line <= 0)
        {
            return null;
        }

        var offset = 0;
        for (var i = 1; i < line; i++)
        {
            var length = text.AsSpan(offset).IndexOf('\n');
            if (length < 0)
            {
                return null;
            }

            offset += length + 1;
        }

        return offset;
    }
}
