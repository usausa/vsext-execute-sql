namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Data.Common;
using System.Text;

public static class ConnectionStringExpander
{
    private const string Prefix = "${env:";

    private const char Suffix = '}';

    public static string? Expand(string connectionString, out IReadOnlyList<string> missingVariables)
    {
        if (!connectionString.Contains(Prefix, StringComparison.Ordinal))
        {
            missingVariables = [];
            return connectionString;
        }

        var missing = new List<string>();
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
        foreach (var key in builder.Keys.Cast<string>().ToList())
        {
            builder[key] = ExpandValue((string)builder[key], missing);
        }

        missingVariables = missing;
        return missing.Count == 0 ? builder.ConnectionString : null;
    }

    private static string ExpandValue(string value, List<string> missing)
    {
        var result = new StringBuilder();
        var position = 0;
        while (value.IndexOf(Prefix, position, StringComparison.Ordinal) is var start and >= 0)
        {
            var nameStart = start + Prefix.Length;
            var end = value.IndexOf(Suffix, nameStart);
            if (end < 0)
            {
                break;
            }

            var name = value[nameStart..end];
            var variable = Environment.GetEnvironmentVariable(name);
            if (variable is null)
            {
                missing.Add(name);
            }

            result.Append(value, position, start - position).Append(variable);
            position = end + 1;
        }

        return result.Append(value, position, value.Length - position).ToString();
    }
}
