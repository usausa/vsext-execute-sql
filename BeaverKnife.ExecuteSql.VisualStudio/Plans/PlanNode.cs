namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Plans;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class PlanNode : NotifyPropertyChangedObject
{
    private readonly Action<PlanNode> selected;

    public PlanNode(PlanOperator value, PlanScale scale, Action<PlanNode> selected)
    {
        this.selected = selected;
        var percentage = scale.GetPercentage(value);
        var factor = Math.Max(1, value.ActualRows ?? 0) / Math.Max(1, value.EstimatedRows ?? 0);
        var hasFactor = (value.ActualRows is not null) && (value.EstimatedRows is not null);
        Rows = value.ActualRows ?? value.EstimatedRows;
        Icon = PlanAppearance.GetIcon(value.Kind);
        Group = PlanAppearance.GetGroup(value.Kind, scale.IsEmpty);
        Name = value.Name;
        Detail = String.Join(' ', new[] { value.Detail, value.Role is null ? null : $"[{value.Role}]" }.Where(static x => x is not null));
        Target = value.Target?.FormatName() ?? string.Empty;
        Condition = value.Condition ?? string.Empty;
        Warning = String.Join(Environment.NewLine, value.Warnings);
        Time = PlanFormat.FormatTime(value.SelfMs);
        Percentage = PlanFormat.FormatPercentage(percentage);
        Bar = Math.Clamp((percentage ?? 0) / 100, 0, 1);
        Heat = PlanAppearance.GetHeat(percentage);
        EstimatedRows = PlanFormat.FormatNumber(value.EstimatedRows);
        ActualRows = PlanFormat.FormatNumber(value.ActualRows);
        Factor = PlanFormat.FormatFactor(hasFactor ? factor : null);
        Mismatch = PlanAppearance.GetMismatch(hasFactor ? factor : null);
        Loops = PlanFormat.FormatNumber(value.Loops);
        Reads = PlanFormat.FormatNumber(value.LogicalReads);
        Figures = CreateFigures(value).Where(static x => x.Value.Length > 0).ToList();
        Properties = value.Properties.Select(static x => new PlanItem(x.Name, x.Value)).ToList();
        Children = value.Children.Select(x => new PlanNode(x, scale, selected)).ToList();
    }

    public double? Rows { get; }

    [DataMember]
    public bool IsSelected
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && value)
            {
                selected(this);
            }
        }
    }

    [DataMember]
    public bool IsExpanded { get; set => SetProperty(ref field, value); } = true;

    [DataMember]
    public string Icon { get; }

    [DataMember]
    public string Group { get; }

    [DataMember]
    public string Name { get; }

    [DataMember]
    public string Detail { get; }

    [DataMember]
    public string Target { get; }

    [DataMember]
    public string Condition { get; }

    [DataMember]
    public string Warning { get; }

    [DataMember]
    public string Time { get; }

    [DataMember]
    public string Percentage { get; }

    [DataMember]
    public double Bar { get; }

    [DataMember]
    public string Heat { get; }

    [DataMember]
    public string EstimatedRows { get; }

    [DataMember]
    public string ActualRows { get; }

    [DataMember]
    public string Factor { get; }

    [DataMember]
    public string Mismatch { get; }

    [DataMember]
    public string Loops { get; }

    [DataMember]
    public string Reads { get; }

    [DataMember]
    public IReadOnlyList<PlanItem> Figures { get; }

    [DataMember]
    public IReadOnlyList<PlanItem> Properties { get; }

    [DataMember]
    public IReadOnlyList<PlanNode> Children { get; }

    public IEnumerable<PlanNode> Enumerate() => Children.SelectMany(static x => x.Enumerate()).Prepend(this);

    private static PlanItem[] CreateFigures(PlanOperator value) =>
    [
        new("Self time (ms)", PlanFormat.FormatTime(value.SelfMs)),
        new("Total time (ms)", PlanFormat.FormatTime(value.ElapsedMs)),
        new("CPU time (ms)", PlanFormat.FormatTime(value.CpuMs)),
        new("Self cost", PlanFormat.FormatCost(value.SelfCost)),
        new("Total cost", PlanFormat.FormatCost(value.Cost)),
        new("Estimated rows", PlanFormat.FormatNumber(value.EstimatedRows)),
        new("Actual rows", PlanFormat.FormatNumber(value.ActualRows)),
        new("Loops", PlanFormat.FormatNumber(value.Loops)),
        new("Logical reads", PlanFormat.FormatNumber(value.LogicalReads)),
        new("Physical reads", PlanFormat.FormatNumber(value.PhysicalReads)),
        new("Workers", PlanFormat.FormatNumber(value.Workers))
    ];
}
