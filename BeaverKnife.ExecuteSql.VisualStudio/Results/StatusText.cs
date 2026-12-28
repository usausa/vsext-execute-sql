namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Globalization;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal static class StatusText
{
    private const string Separator = "  |  ";

    public static string FormatRunning(string action, TimeSpan elapsed, string target, bool isCanceling) =>
        String.Create(CultureInfo.InvariantCulture, $"{(isCanceling ? "Canceling" : action)}... {(long)elapsed.TotalSeconds:N0} s{Separator}{target}");

    public static string FormatEnd(EndEvent end, IReadOnlyList<ResultSetEndEvent> results, string connection)
    {
        var items = new List<string> { FormatStatus(end.Status) };
        if (results.Count > 0)
        {
            items.Add(FormatRows(results));
        }

        items.Add(FormatElapsed(end.ElapsedMs));
        items.Add(connection);
        return String.Join(Separator, items);
    }

    public static string FormatFailure(string connection) => $"Failed{Separator}{connection}";

    public static string FormatTermination(string connection) => $"Canceled{Separator}{connection}";

    private static string FormatStatus(ExecutionStatus status) => status switch
    {
        ExecutionStatus.Ok => "Completed",
        ExecutionStatus.Canceled => "Canceled",
        _ => "Failed"
    };

    private static string FormatRows(IReadOnlyList<ResultSetEndEvent> results)
    {
        var count = results.Sum(static x => x.Rows);
        var rows = String.Create(CultureInfo.InvariantCulture, $"{count:N0} {(count == 1 ? "row" : "rows")}");
        var text = results.Count == 1 ? rows : String.Create(CultureInfo.InvariantCulture, $"{rows} in {results.Count:N0} results");
        return results.All(static x => x.Total == x.Rows) ? text : $"{text} (incomplete)";
    }

    public static string FormatCount(ResultSetEndEvent resultSetEnd) => resultSetEnd.Total switch
    {
        null => String.Create(CultureInfo.InvariantCulture, $"{resultSetEnd.Rows:N0}+"),
        { } total when total != resultSetEnd.Rows => String.Create(CultureInfo.InvariantCulture, $"{resultSetEnd.Rows:N0} of {total:N0}"),
        _ => String.Create(CultureInfo.InvariantCulture, $"{resultSetEnd.Rows:N0}")
    };

    private static string FormatElapsed(double milliseconds) => milliseconds < 1000
        ? String.Create(CultureInfo.InvariantCulture, $"{milliseconds:F0} ms")
        : String.Create(CultureInfo.InvariantCulture, $"{milliseconds / 1000:N1} s");
}
