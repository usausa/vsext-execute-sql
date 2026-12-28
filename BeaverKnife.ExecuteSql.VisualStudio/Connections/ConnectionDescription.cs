namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Data.Common;

internal static class ConnectionDescription
{
    private static readonly string[] ServerKeys = ["Data Source", "DataSource", "Filename", "Server", "Host", "Address", "Addr", "Network Address"];

    private static readonly string[] DatabaseKeys = ["Initial Catalog", "Database"];

    public static string Create(string connectionString)
    {
        var builder = new DbConnectionStringBuilder();
        try
        {
            builder.ConnectionString = connectionString;
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }

        return String.Join(" / ", new[] { FindValue(builder, ServerKeys), FindValue(builder, DatabaseKeys) }.Where(static x => !String.IsNullOrEmpty(x)));
    }

    private static string? FindValue(DbConnectionStringBuilder builder, IEnumerable<string> keys)
    {
        foreach (var key in keys)
        {
            if (builder.TryGetValue(key, out var value))
            {
                return value.ToString();
            }
        }

        return null;
    }
}
