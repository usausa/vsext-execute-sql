namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class PlanView : NotifyPropertyChangedObject
{
    public PlanView(PlanEvent plan)
    {
        var scale = new PlanScale(plan.Statement.Root);
        Root = new PlanNode(plan.Statement.Root, scale, Select);
        Columns = new PlanColumns(Root, scale.IsTime);
        Rows = [Root];
        Summary = CreateSummary(plan, Root.Enumerate().Count());
        Notes = CreateNotes(plan.Statement).ToList();
        SelectCommand = new AsyncCommand((parameter, _, _) =>
        {
            (parameter as PlanNode)?.IsSelected = true;
            return Task.CompletedTask;
        });
    }

    public PlanNode Root { get; }

    [DataMember]
    public PlanColumns Columns { get; }

    [DataMember]
    public IReadOnlyList<PlanNode> Rows { get; }

    [DataMember]
    public string Summary { get; }

    [DataMember]
    public IReadOnlyList<PlanNote> Notes { get; }

    [DataMember]
    public PlanNode? Selected { get; private set => SetProperty(ref field, value); }

    [DataMember]
    public AsyncCommand SelectCommand { get; }

    [DataMember]
    public PlanGraph? Graph { get; private set => SetProperty(ref field, value); }

    public void CreateGraph()
    {
        Graph ??= new PlanGraph(Root);
    }

    private void Select(PlanNode node)
    {
        var previous = Selected;
        Selected = node;
        if (previous != node)
        {
            previous?.IsSelected = false;
        }
    }

    private static string CreateSummary(PlanEvent plan, int count)
    {
        var statement = plan.Statement;
        var parts = new[]
        {
            plan.Mode == PlanMode.Actual ? "Actual plan" : "Estimated plan",
            statement.PlanningMs is { } planning ? $"planning {PlanFormat.FormatTime(planning)} ms" : null,
            statement.Cost is { } cost ? $"cost {PlanFormat.FormatCost(cost)}" : null,
            $"{PlanFormat.FormatNumber(count)} {(count == 1 ? "operator" : "operators")}"
        };
        return String.Join("  |  ", parts.Where(static x => x is not null));
    }

    private static IEnumerable<PlanNote> CreateNotes(PlanStatement statement)
    {
        if (statement.Properties.Count > 0)
        {
            yield return new PlanNote("StatusInformation", String.Join("  |  ", statement.Properties.Select(static x => $"{x.Name}: {x.Value}")));
        }

        foreach (var warning in statement.Warnings)
        {
            yield return new PlanNote("StatusWarning", warning);
        }

        foreach (var suggestion in statement.Suggestions)
        {
            yield return new PlanNote("IntellisenseLightBulb", suggestion.Text, suggestion.Sql ?? suggestion.Text);
        }
    }
}
