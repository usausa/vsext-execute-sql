namespace BeaverKnife.ExecuteSql.Tools.Commands;

internal sealed record ConnectionTarget(string ConnectionString, string BaseDirectory, int CommandTimeout);
