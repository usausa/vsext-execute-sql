namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal static class ConfigurationLoader
{
    public static ConnectionConfiguration? Load(string sqlPath, List<ExecutionError> errors)
    {
        var directory = Path.GetDirectoryName(sqlPath)!;
        if (ConfigurationResolver.Find(directory) is not { } root)
        {
            errors.Add(new ExecutionError($"No configuration file was found in '{directory}' or its parent directories. Create '{ConfigurationKeys.FileName}'."));
            return null;
        }

        var configuration = ConfigurationResolver.Resolve(root);
        if (configuration.Settings is not { } settings)
        {
            errors.AddRange(configuration.Errors.Select(CreateError));
            return null;
        }

        if (settings.Connections.Count == 0)
        {
            errors.Add(new ExecutionError($"There is no connection. Add one to '{ConfigurationKeys.Connections}' in '{Path.Combine(root, ConfigurationKeys.FileName)}'."));
            return null;
        }

        return new ConnectionConfiguration(root, settings);
    }

    public static ExecutionError CreateError(ConfigurationError error) =>
        new($"{Path.GetFileName(error.Path)}: {error.Message}", new FileLocation(error.Path, error.Line ?? 1, 1));
}
