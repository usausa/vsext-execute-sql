namespace BeaverKnife.ExecuteSql.Core.Configuration;

public sealed record ConfigurationError(string Path, int? Line, string Message);
