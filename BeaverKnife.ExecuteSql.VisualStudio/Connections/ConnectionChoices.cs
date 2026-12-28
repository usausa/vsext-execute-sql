namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Runtime.Serialization;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class ConnectionChoices : NotifyPropertyChangedObject
{
    private readonly string directory;

    private readonly Func<string, string, bool> save;

    private int selectedIndex;

    public ConnectionChoices(ConnectionConfiguration configuration, Func<string, string, bool> save)
    {
        this.save = save;
        directory = configuration.Directory;
        selectedIndex = configuration.SelectedIndex;
        Items = [.. configuration.Settings.Connections.Select(static x => new ConnectionItem(x))];
    }

    [DataMember]
    public ObservableList<ConnectionItem> Items { get; }

    [DataMember]
    public int SelectedIndex
    {
        get => selectedIndex;
        set
        {
            if ((value < 0) || (value == selectedIndex))
            {
                return;
            }

            if (save(directory, Items[value].Name))
            {
                selectedIndex = value;
            }
            else
            {
                RaiseNotifyPropertyChangedEvent(nameof(SelectedIndex));
            }
        }
    }

    public bool Update(ConnectionChoices other)
    {
        if (!String.Equals(directory, other.directory, StringComparison.OrdinalIgnoreCase) || !Items.Select(static x => x.Title).SequenceEqual(other.Items.Select(static x => x.Title)))
        {
            return false;
        }

        if (selectedIndex != other.selectedIndex)
        {
            selectedIndex = other.selectedIndex;
            RaiseNotifyPropertyChangedEvent(nameof(SelectedIndex));
        }

        return true;
    }
}
