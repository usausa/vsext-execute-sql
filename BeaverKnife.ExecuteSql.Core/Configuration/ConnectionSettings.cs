namespace BeaverKnife.ExecuteSql.Core.Configuration;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ConnectionSettings
{
    public required string Name { get; init; }

    public required DatabaseProvider Provider { get; init; }

    public required string ConnectionString { get; init; }

    public ConfirmMode Confirm { get; init; } = ConfirmMode.WithoutWhere;
}
