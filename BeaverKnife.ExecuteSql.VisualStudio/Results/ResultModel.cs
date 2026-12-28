namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.VisualStudio.Connections;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class ResultModel : NotifyPropertyChangedObject
{
    private readonly MessageTab messages = new();

    public ResultModel(ConnectionList connections, AsyncCommand executeCommand, AsyncCommand cancelCommand, AsyncCommand setupCommand, AsyncCommand openCommand, AsyncCommand copyCommand, AsyncCommand visibilityCommand)
    {
        Connections = connections;
        ExecuteCommand = executeCommand;
        CancelCommand = cancelCommand;
        CancelCommand.CanExecute = false;
        SetupCommand = setupCommand;
        OpenCommand = openCommand;
        CopyCommand = copyCommand;
        VisibilityCommand = visibilityCommand;
        Tabs = [messages];
    }

    [DataMember]
    public ConnectionList Connections { get; }

    [DataMember]
    public AsyncCommand ExecuteCommand { get; }

    [DataMember]
    public AsyncCommand CancelCommand { get; }

    [DataMember]
    public AsyncCommand SetupCommand { get; }

    [DataMember]
    public AsyncCommand OpenCommand { get; }

    [DataMember]
    public AsyncCommand CopyCommand { get; }

    [DataMember]
    public AsyncCommand VisibilityCommand { get; }

    [DataMember]
    public ObservableList<ResultTab> Tabs { get; }

    [DataMember]
    public string Status { get; set => SetProperty(ref field, value); } = "Ready";

    [DataMember]
    public string SetupTitle { get; set => SetProperty(ref field, value); } = string.Empty;

    [DataMember]
    public string SetupIcon { get; set => SetProperty(ref field, value); } = "KnownMonikers.Download";

    public IReadOnlyList<MessageRow> Messages => messages.Rows;

    public IEnumerable<TableTab> Tables => Tabs.OfType<TableTab>();

    public void Clear()
    {
        SetupTitle = string.Empty;
        SelectMessages();
        Tabs.RemoveRange(0, Tabs.Count - 1);
        messages.Change(messages.Rows.Clear);
    }

    public void SelectMessages()
    {
        foreach (var tab in Tabs)
        {
            tab.IsSelected = tab == messages;
        }

        messages.Change(messages.NotifySelected);
    }

    public void AddTable(TableTab table)
    {
        if (Tabs.Count == 1)
        {
            messages.IsSelected = false;
            table.IsSelected = true;
            table.Change(table.NotifySelected);
        }

        Tabs.Insert(Tabs.Count - 1, table);
    }

    public void AddMessage(MessageRow row)
    {
        messages.Change(() => messages.Rows.Add(row));
    }
}
