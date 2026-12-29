namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.VisualStudio.Connections;
using BeaverKnife.ExecuteSql.VisualStudio.Plans;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class ResultModel : NotifyPropertyChangedObject
{
    private readonly MessageTab messages = new();

    public ResultModel(ConnectionList connections, AsyncCommand executeCommand, AsyncCommand estimatedPlanCommand, AsyncCommand actualPlanCommand, AsyncCommand cancelCommand, AsyncCommand setupCommand, AsyncCommand openCommand, AsyncCommand copyCommand, AsyncCommand savePlanCommand, AsyncCommand visibilityCommand)
    {
        Connections = connections;
        ExecuteCommand = executeCommand;
        EstimatedPlanCommand = estimatedPlanCommand;
        ActualPlanCommand = actualPlanCommand;
        CancelCommand = cancelCommand;
        CancelCommand.CanExecute = false;
        SetupCommand = setupCommand;
        OpenCommand = openCommand;
        CopyCommand = copyCommand;
        SavePlanCommand = savePlanCommand;
        VisibilityCommand = visibilityCommand;
        Tabs = [messages];
    }

    [DataMember]
    public ConnectionList Connections { get; }

    [DataMember]
    public AsyncCommand ExecuteCommand { get; }

    [DataMember]
    public AsyncCommand EstimatedPlanCommand { get; }

    [DataMember]
    public AsyncCommand ActualPlanCommand { get; }

    [DataMember]
    public AsyncCommand CancelCommand { get; }

    [DataMember]
    public AsyncCommand SetupCommand { get; }

    [DataMember]
    public AsyncCommand OpenCommand { get; }

    [DataMember]
    public AsyncCommand CopyCommand { get; }

    [DataMember]
    public AsyncCommand SavePlanCommand { get; }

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
        Select(messages);
    }

    private void Select(ResultTab selected)
    {
        foreach (var tab in Tabs)
        {
            tab.IsSelected = tab == selected;
        }

        selected.IsSelected = true;
        selected.Change(selected.NotifySelected);
    }

    public void AddTable(TableTab table)
    {
        if (Tabs.Count == 1)
        {
            Select(table);
        }

        Tabs.Insert(Tables.Count(), table);
    }

    public void AddPlan(PlanTab plan)
    {
        Select(plan);
        Tabs.Insert(Tabs.Count - 1, plan);
    }

    public void AddMessage(MessageRow row)
    {
        messages.Change(() => messages.Rows.Add(row));
    }
}
