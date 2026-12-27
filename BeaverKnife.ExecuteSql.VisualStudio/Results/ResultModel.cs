namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class ResultModel : NotifyPropertyChangedObject
{
    private readonly MessageTab messages = new();

    public ResultModel(AsyncCommand executeCommand, AsyncCommand openCommand, AsyncCommand visibilityCommand)
    {
        ExecuteCommand = executeCommand;
        OpenCommand = openCommand;
        VisibilityCommand = visibilityCommand;
        Tabs = [messages];
    }

    [DataMember]
    public AsyncCommand ExecuteCommand { get; }

    [DataMember]
    public AsyncCommand OpenCommand { get; }

    [DataMember]
    public AsyncCommand VisibilityCommand { get; }

    [DataMember]
    public ObservableList<ResultTab> Tabs { get; }

    [DataMember]
    public string Status { get; set => SetProperty(ref field, value); } = "Ready";

    public IReadOnlyList<MessageRow> Messages => messages.Rows;

    public void Clear()
    {
        messages.Change(messages.Rows.Clear);
    }

    public void AddMessage(MessageRow row)
    {
        messages.Change(() => messages.Rows.Add(row));
    }
}
