namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;

internal sealed record ConnectionConfiguration(string Directory, ExecutionSettings Settings)
{
    public int SelectedIndex => Settings.FindConnection() is { } connection ? Settings.Connections.ToList().IndexOf(connection) : -1;
}
