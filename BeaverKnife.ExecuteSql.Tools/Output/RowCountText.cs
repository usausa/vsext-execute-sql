namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class RowCountText
{
    public static string Format(ResultSetEndEvent resultSetEnd)
    {
        var rows = resultSetEnd.Rows == 1 ? "1 row" : $"{resultSetEnd.Rows} rows";
        return resultSetEnd.Total switch
        {
            null => $"(first {rows})",
            { } total when total != resultSetEnd.Rows => $"(first {resultSetEnd.Rows} of {total} rows)",
            _ => $"({rows})"
        };
    }
}
