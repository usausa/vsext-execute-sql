namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal static class ConfigurationLoader
{
    public static ConnectionConfiguration? Load(string directory, List<ExecutionError> errors)
    {
        if (ConfigurationResolver.Find(directory) is not { } root)
        {
            errors.Add(new ExecutionError($"No configuration file was found in '{directory}' or its parent directories.", Action: ErrorAction.CreateConfiguration));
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
            var path = ConfigurationResolver.GetPaths(root).First(File.Exists);
            errors.Add(new ExecutionError($"There is no connection. Add one to '{ConfigurationKeys.Connections}' in '{path}'.", new FileLocation(path, 1, 1), ErrorAction.OpenFile));
            return null;
        }

        return new ConnectionConfiguration(root, settings);
    }

    public static ExecutionError CreateError(ConfigurationError error) =>
        new($"{Path.GetFileName(error.Path)}: {error.Message}", new FileLocation(error.Path, error.Line ?? 1, 1));
}
