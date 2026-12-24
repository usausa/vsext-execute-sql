namespace BeaverKnife.ExecuteSql.Core.Configuration;

public sealed record ResolvedConfiguration(string Directory, ExecutionSettings? Settings, IReadOnlyList<ConfigurationError> Errors);
