namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Runtime.Serialization;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class ConnectionDialogModel : NotifyPropertyChangedObject
{
    public ConnectionDialogModel(ConnectionConfiguration configuration)
    {
        Message = CreateMessage(configuration);
        Items = [.. configuration.Settings.Connections.Select(static x => new ConnectionItem(x))];
        SelectedIndex = Math.Max(configuration.SelectedIndex, 0);
    }

    [DataMember]
    public string Message { get; }

    [DataMember]
    public ObservableList<ConnectionItem> Items { get; }

    [DataMember]
    public int SelectedIndex { get; set; }

    [DataMember]
    public bool IsActive { get; set => SetProperty(ref field, value); }

    private static string CreateMessage(ConnectionConfiguration configuration)
    {
        var text = $"Select the connection for the SQL files in '{configuration.Directory}'.";
        return (configuration.SelectedIndex < 0) && (configuration.Settings.SelectedConnection is { } name)
            ? $"The connection '{name}' no longer exists. {text}"
            : text;
    }
}
