namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Data.Common;
using System.Globalization;
using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class SettingsBuilder
{
    private readonly OrderedDictionary<string, ConnectionValues> connections = new(StringComparer.Ordinal);

    private readonly List<ConfigurationError> errors;

    private ExecutionSettings settings = new() { Connections = [] };

    public SettingsBuilder(List<ConfigurationError> errors)
    {
        this.errors = errors;
    }

    public void Apply(IReadOnlyList<ConfigurationEntry> entries)
    {
        foreach (var entry in entries)
        {
            switch (entry.Name)
            {
                case ConfigurationKeys.Schema:
                    ReadString(entry);
                    break;
                case ConfigurationKeys.Connections:
                    ApplyConnections(entry);
                    break;
                case ConfigurationKeys.SelectedConnection:
                    settings = settings with { SelectedConnection = ReadString(entry) };
                    break;
                case ConfigurationKeys.MaxRows:
                    settings = settings with { MaxRows = ReadCount(entry) };
                    break;
                case ConfigurationKeys.MaxCellLength:
                    settings = settings with { MaxCellLength = ReadCount(entry) };
                    break;
                case ConfigurationKeys.CommandTimeout:
                    settings = settings with { CommandTimeout = ReadCount(entry) };
                    break;
                default:
                    AddUnknownKey(entry);
                    break;
            }
        }
    }

    private void ApplyConnections(ConfigurationEntry connectionsEntry)
    {
        foreach (var entry in ReadObject(connectionsEntry))
        {
            if (!connections.TryGetValue(entry.Name, out var values))
            {
                values = new ConnectionValues(entry);
                connections.Add(entry.Name, values);
            }

            ApplyConnection(entry, values);
        }
    }

    private void ApplyConnection(ConfigurationEntry connectionEntry, ConnectionValues values)
    {
        foreach (var entry in ReadObject(connectionEntry))
        {
            switch (entry.Name)
            {
                case ConfigurationKeys.Provider:
                    values.Provider = ReadProvider(entry);
                    break;
                case ConfigurationKeys.ConnectionString:
                    values.ConnectionString = ReadConnectionString(entry);
                    break;
                case ConfigurationKeys.Confirm:
                    values.Confirm = ReadConfirm(entry);
                    break;
                default:
                    AddUnknownKey(entry);
                    break;
            }
        }
    }

    public ExecutionSettings? Build()
    {
        if (errors.Count > 0)
        {
            return null;
        }

        var result = new List<ConnectionSettings>();
        foreach (var (name, values) in connections)
        {
            if (values is { Provider: { } provider, ConnectionString: { } connectionString })
            {
                result.Add(new ConnectionSettings { Name = name, Provider = provider, ConnectionString = connectionString, Confirm = values.Confirm });
                continue;
            }

            if (values.Provider is null)
            {
                AddMissingKey(values.Entry, ConfigurationKeys.Provider);
            }

            if (values.ConnectionString is null)
            {
                AddMissingKey(values.Entry, ConfigurationKeys.ConnectionString);
            }
        }

        return errors.Count == 0 ? settings with { Connections = result } : null;
    }

    private DatabaseProvider? ReadProvider(ConfigurationEntry entry)
    {
        var provider = DatabaseProvider.Find(entry.Value);
        if (provider is null)
        {
            AddInvalidValue(entry, FormatNames(DatabaseProvider.All.Select(static x => x.Name)));
        }

        return provider;
    }

    private ConfirmMode ReadConfirm(ConfigurationEntry entry)
    {
        var confirm = ProtocolNames.ConfirmModes.Find(entry.Value);
        if (confirm is null)
        {
            AddInvalidValue(entry, FormatNames(ProtocolNames.ConfirmModes.Names));
        }

        return confirm ?? ConfirmMode.WithoutWhere;
    }

    private string ReadConnectionString(ConfigurationEntry entry)
    {
        var value = ReadString(entry);
        try
        {
            _ = new DbConnectionStringBuilder { ConnectionString = value };
        }
        catch (ArgumentException ex)
        {
            AddInvalidValue(entry, ex.Message);
        }

        return value;
    }

    private string ReadString(ConfigurationEntry entry)
    {
        if (entry.Kind == JsonTokenType.String)
        {
            return entry.Value;
        }

        AddInvalidValue(entry, "Use a string.");
        return string.Empty;
    }

    private int ReadCount(ConfigurationEntry entry)
    {
        if ((entry.Kind == JsonTokenType.Number) && Int32.TryParse(entry.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
        {
            return count;
        }

        AddInvalidValue(entry, "Use an integer from 0 to 2147483647.");
        return 0;
    }

    private IReadOnlyList<ConfigurationEntry> ReadObject(ConfigurationEntry entry)
    {
        if (entry.Kind != JsonTokenType.StartObject)
        {
            AddInvalidValue(entry, "Use an object.");
        }

        return entry.Children;
    }

    private void AddUnknownKey(ConfigurationEntry entry) => errors.Add(entry.CreateError($"Unknown key '{entry.Key}'."));

    private void AddMissingKey(ConfigurationEntry entry, string name) => errors.Add(entry.CreateError($"Missing key '{entry.Key}.{name}'."));

    private void AddInvalidValue(ConfigurationEntry entry, string reason) => errors.Add(entry.CreateError($"Invalid value for '{entry.Key}'. {reason}"));

    private static string FormatNames(IEnumerable<string> names) => $"Use one of {String.Join(", ", names.Select(static x => $"'{x}'"))}.";

    private sealed class ConnectionValues
    {
        public ConnectionValues(ConfigurationEntry entry)
        {
            Entry = entry;
        }

        public ConfigurationEntry Entry { get; }

        public DatabaseProvider? Provider { get; set; }

        public string? ConnectionString { get; set; }

        public ConfirmMode Confirm { get; set; } = ConfirmMode.WithoutWhere;
    }
}
