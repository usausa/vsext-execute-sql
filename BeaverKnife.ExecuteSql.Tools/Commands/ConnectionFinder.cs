namespace BeaverKnife.ExecuteSql.Tools.Commands;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class ConnectionFinder
{
    private readonly DatabaseProvider provider;

    private readonly List<string> errors;

    public ConnectionFinder(DatabaseProvider provider, List<string> errors)
    {
        this.provider = provider;
        this.errors = errors;
    }

    public ConnectionTarget? Find(string directory, string? name)
    {
        if (ConfigurationResolver.Find(directory) is not { } root)
        {
            errors.Add($"No configuration file was found in '{directory}' or its parent directories. Create '{ConfigurationKeys.FileName}', or use '--connection-string'.");
            return null;
        }

        var configuration = ConfigurationResolver.Resolve(root);
        if (configuration.Settings is not { } settings)
        {
            errors.AddRange(configuration.Errors.Select(static x => x.Line is null ? $"{x.Path}: {x.Message}" : $"{x.Path}({x.Line}): {x.Message}"));
            return null;
        }

        return (SelectConnection(settings, name) is { } connection) && (CreateTarget(connection.ConnectionString, root, settings.CommandTimeout) is { } target)
            ? target with { Name = connection.Name, Confirm = connection.Confirm ?? ConfirmMode.Never }
            : null;
    }

    public ConnectionTarget? CreateTarget(string connectionString, string baseDirectory, int commandTimeout)
    {
        if (ConnectionStringExpander.Expand(connectionString, out var missingVariables) is { } expanded)
        {
            return new ConnectionTarget(expanded, baseDirectory, commandTimeout);
        }

        errors.AddRange(missingVariables.Select(static x => $"The environment variable '{x}' is not set."));
        return null;
    }

    private ConnectionSettings? SelectConnection(ExecutionSettings settings, string? name)
    {
        var candidates = settings.Connections.Where(x => x.Provider == provider).ToList();
        if (name is null)
        {
            return candidates.Find(x => x.Name == settings.SelectedConnection) ?? SelectOnlyConnection(candidates);
        }

        var connection = settings.Connections.FirstOrDefault(x => x.Name == name);
        if (connection is null)
        {
            errors.Add($"Unknown connection '{name}'. {FormatCandidates(candidates)}");
            return null;
        }

        if (connection.Provider != provider)
        {
            errors.Add($"The connection '{name}' is for '{connection.Provider}'. Use '{connection.Provider.CommandName}'.");
            return null;
        }

        return connection;
    }

    private ConnectionSettings? SelectOnlyConnection(List<ConnectionSettings> candidates)
    {
        if (candidates is [var connection])
        {
            return connection;
        }

        errors.Add(candidates.Count == 0 ? FormatCandidates(candidates) : $"There are two or more connections. {FormatCandidates(candidates)}");
        return null;
    }

    private string FormatCandidates(List<ConnectionSettings> candidates) => candidates.Count == 0
        ? $"There is no connection for '{provider}'."
        : $"Use '--connection' with one of {String.Join(", ", candidates.Select(static x => $"'{x.Name}'"))}.";
}
