namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanGraph
{
    private const double Margin = 12;
    private const double HorizontalGap = 84;
    private const double Top = -0.5;
    private const double Bottom = PlanGraphRow.Height + 0.5;
    private const double MinScale = 0.8;

    private readonly List<PlanGraphRow> rows = [new()];

    public PlanGraph(PlanNode root)
    {
        Place(root, new PlanCard(root, Margin));
        Width = rows.SelectMany(static x => x.Cards).Max(static x => x.X) + PlanCard.Width + Margin;
    }

    [DataMember]
    public IReadOnlyList<PlanGraphRow> Rows => rows;

    [DataMember]
    public double Width { get; }

    [DataMember]
    public double MinWidth => Width * MinScale;

    private void Place(PlanNode node, PlanCard card)
    {
        var first = rows.Count - 1;
        rows[first].Cards.Add(card);
        if (node.Children.Count == 0)
        {
            return;
        }

        var x = card.X + PlanCard.Width + HorizontalGap;
        var starts = new List<int>();
        foreach (var child in node.Children)
        {
            if (starts.Count > 0)
            {
                rows.Add(new PlanGraphRow());
            }

            starts.Add(rows.Count - 1);
            Place(child, new PlanCard(child, x, HorizontalGap));
        }

        Connect(card, node.Children.Select(PlanLine.GetThickness).ToList(), starts);
    }

    private void Connect(PlanCard parent, List<double> thicknesses, List<int> starts)
    {
        var left = parent.X + PlanCard.Width;
        var right = left + HorizontalGap;
        var middle = left + (HorizontalGap * 0.4);
        var size = 5 + thicknesses.Max();
        var end = left + size - 1;
        var thickness = 0.0;
        for (var i = starts.Count - 1; i > 0; i--)
        {
            var lines = rows[starts[i]].Lines;
            if (thicknesses[i] > thickness)
            {
                lines.Add(new PlanLine(thicknesses[i], (right, PlanCard.Center), (middle, PlanCard.Center), (middle, Top)));
                AddLine(lines, thickness, (middle, PlanCard.Center), (middle, Bottom));
                thickness = thicknesses[i];
            }
            else
            {
                lines.Add(new PlanLine(thicknesses[i], (right, PlanCard.Center), (middle, PlanCard.Center)));
                lines.Add(new PlanLine(thickness, (middle, Top), (middle, Bottom)));
            }

            for (var j = starts[i] - 1; j > starts[i - 1]; j--)
            {
                rows[j].Lines.Add(new PlanLine(thickness, (middle, Top), (middle, Bottom)));
            }
        }

        var row = rows[starts[0]];
        row.Arrows.Add(PlanLine.CreateArrow(left, PlanCard.Center, size));
        if (thicknesses[0] < thickness)
        {
            row.Lines.Add(new PlanLine(thicknesses[0], (right, PlanCard.Center), (middle, PlanCard.Center)));
            row.Lines.Add(new PlanLine(thickness, (middle, Bottom), (middle, PlanCard.Center), (end, PlanCard.Center)));
        }
        else
        {
            row.Lines.Add(new PlanLine(thicknesses[0], (right, PlanCard.Center), (end, PlanCard.Center)));
            AddLine(row.Lines, thickness, (middle, PlanCard.Center), (middle, Bottom));
        }
    }

    private static void AddLine(List<PlanLine> lines, double thickness, params ReadOnlySpan<(double X, double Y)> points)
    {
        if (thickness > 0)
        {
            lines.Add(new PlanLine(thickness, points));
        }
    }
}
