namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanCard
{
    public const double Width = 200;
    public const double Center = PlanGraphRow.Height / 2;

    public PlanCard(PlanNode node, double x, double gap = 0)
    {
        Node = node;
        X = x;
        Label = (gap > 0) && (node.Rows is { } rows) ? PlanFormat.FormatShortNumber(rows) : string.Empty;
        LabelX = x - (gap * 0.6) + 6;
        LabelY = Center - 16 - (PlanLine.GetThickness(node) / 2);
    }

    [DataMember]
    public PlanNode Node { get; }

    [DataMember]
    public double X { get; }

    [DataMember]
    public string Label { get; }

    [DataMember]
    public double LabelX { get; }

    [DataMember]
    public double LabelY { get; }
}
