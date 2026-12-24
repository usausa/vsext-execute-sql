namespace BeaverKnife.ExecuteSql.Core.Configuration;

public sealed record ExecutionSettings
{
    public required IReadOnlyList<ConnectionSettings> Connections { get; init; }

    public string? SelectedConnection { get; init; }

    public int MaxRows { get; init; } = 1000;

    public int MaxCellLength { get; init; } = 65535;

    public int CommandTimeout { get; init; }

    public ConnectionSettings? FindConnection() =>
        Connections.Count == 1 ? Connections[0] : Connections.FirstOrDefault(x => x.Name == SelectedConnection);
}
