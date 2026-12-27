namespace BeaverKnife.ExecuteSql.Tools.Commands;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed record ConnectionTarget(string ConnectionString, string BaseDirectory, int CommandTimeout)
{
    public string Name { get; init; } = string.Empty;

    public ConfirmMode Confirm { get; init; } = ConfirmMode.Never;
}
