namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;

internal static class ExecutionTargetFinder
{
    public static ExecutionTarget? Find(string directory, List<ExecutionError> errors)
    {
        if (ConfigurationResolver.Find(directory) is not { } root)
        {
            errors.Add(new ExecutionError($"No configuration file was found in '{directory}' or its parent directories. Create '{ConfigurationKeys.FileName}'."));
            return null;
        }

        var configuration = ConfigurationResolver.Resolve(root);
        if (configuration.Settings is not { } settings)
        {
            errors.AddRange(configuration.Errors.Select(static x => new ExecutionError($"{Path.GetFileName(x.Path)}: {x.Message}", new FileLocation(x.Path, x.Line ?? 1, 1))));
            return null;
        }

        return SelectConnection(settings, root, errors) is { } connection ? CreateTarget(connection, settings, root, errors) : null;
    }

    private static ConnectionSettings? SelectConnection(ExecutionSettings settings, string root, List<ExecutionError> errors)
    {
        if (settings.FindConnection() is { } connection)
        {
            return connection;
        }

        errors.Add(settings.Connections.Count == 0
            ? new ExecutionError($"There is no connection. Add one to '{ConfigurationKeys.Connections}' in '{Path.Combine(root, ConfigurationKeys.FileName)}'.")
            : new ExecutionError($"There are two or more connections. Set '{ConfigurationKeys.SelectedConnection}' in '{Path.Combine(root, ConfigurationKeys.UserFileName)}' to one of {String.Join(", ", settings.Connections.Select(static x => $"'{x.Name}'"))}."));
        return null;
    }

    private static ExecutionTarget? CreateTarget(ConnectionSettings connection, ExecutionSettings settings, string root, List<ExecutionError> errors)
    {
        if (ConnectionStringExpander.Expand(connection.ConnectionString, out var missingVariables) is { } connectionString)
        {
            return new ExecutionTarget(connection, settings, connectionString, root);
        }

        errors.AddRange(missingVariables.Select(static x => new ExecutionError($"The environment variable '{x}' is not set. If it was added after Visual Studio started, restart Visual Studio.")));
        return null;
    }
}
