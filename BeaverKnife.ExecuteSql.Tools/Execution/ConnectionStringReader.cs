namespace BeaverKnife.ExecuteSql.Tools.Execution;

using System.Data.Common;

public static class ConnectionStringReader
{
    private const string QuoteHint = "Enclose a value that contains ';' in double quotes.";

    public static T Read<T>(string connectionString)
        where T : DbConnectionStringBuilder, new()
    {
        var builder = new T();
        return TrySet(() => builder.ConnectionString = connectionString)
            ? builder
            : throw new ConnectionException(null, FindProblem<T>(connectionString), null);
    }

    private static bool TrySet(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException or InvalidCastException or KeyNotFoundException)
        {
            return false;
        }
    }

    private static string FindProblem<T>(string connectionString)
        where T : DbConnectionStringBuilder, new()
    {
        var values = new DbConnectionStringBuilder();
        if (!TrySet(() => values.ConnectionString = connectionString))
        {
            return $"The format of the connection string is invalid. {QuoteHint}";
        }

        var number = 0;
        foreach (string keyword in values.Keys)
        {
            number++;
            var builder = new T();
            if (!TrySet(() => builder[keyword] = values[keyword]))
            {
                return TrySet(() => _ = builder[keyword])
                    ? $"The value of '{keyword}' in the connection string is invalid."
                    : $"Keyword {number} in the connection string is not supported. {QuoteHint}";
            }
        }

        return $"The connection string is invalid. {QuoteHint}";
    }
}
