namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Results;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class PlanTab : ResultTab
{
    private const int MaxTitleLength = 200;

    private const string Template =
        """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <ContentControl Content="{Binding}" ContentTemplate="{DynamicResource PlanTemplate}" Focusable="False" />
        </DataTemplate>
        """;

    private readonly string sqlPath;

    private readonly Action<bool>? viewChanged;

    private readonly List<PlanEvent> plans;

    public PlanTab(PlanEvent plan, string sqlPath, bool isGraph, Action<bool> viewChanged)
        : base("Plan")
    {
        this.sqlPath = sqlPath;
        plans = [plan];
        Statements = [CreateTitle(plan.Statement, 1)];
        Current = new PlanView(plan);
        IsGraph = isGraph;
        this.viewChanged = viewChanged;
    }

    [DataMember]
    public override XamlFragment? Layout { get; } = new(Template);

    [DataMember]
    public ObservableList<string> Statements { get; }

    [DataMember]
    public int SelectedIndex
    {
        get;
        set
        {
            if ((value >= 0) && (value != field))
            {
                field = value;
                ShowSelected();
            }
        }
    }

    [DataMember]
    public PlanView Current { get; private set => SetProperty(ref field, value); }

    [DataMember]
    public bool IsTree
    {
        get => !IsGraph;
        set => IsGraph = !value;
    }

    [DataMember]
    public bool IsGraph
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                RaiseNotifyPropertyChangedEvent(nameof(IsTree));
                CreateGraph(Current);
                viewChanged?.Invoke(value);
            }
        }
    }

    public void Add(PlanEvent plan)
    {
        Change(() =>
        {
            plans.Add(plan);
            Statements.Add(CreateTitle(plan.Statement, plans.Count));
        });
    }

    public PlanFile CreateFile()
    {
        PlanFile? file = null;
        Read(() => file = new PlanFile(sqlPath, plans[SelectedIndex], plans.Count == 1 ? null : SelectedIndex + 1));
        return file!;
    }

    private void ShowSelected()
    {
        PlanView? view = null;
        Read(() => view = new PlanView(plans[SelectedIndex]));
        CreateGraph(view!);
        Current = view!;
    }

    private void CreateGraph(PlanView view)
    {
        if (IsGraph)
        {
            view.CreateGraph();
        }
    }

    private static string CreateTitle(PlanStatement statement, int number)
    {
        var text = String.Join(' ', statement.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var time = statement.ElapsedMs is { } value ? $"{PlanFormat.FormatTime(value)} ms  " : string.Empty;
        return $"{number}:  {time}{(text.Length > MaxTitleLength ? $"{text[..MaxTitleLength]}..." : text)}";
    }
}
