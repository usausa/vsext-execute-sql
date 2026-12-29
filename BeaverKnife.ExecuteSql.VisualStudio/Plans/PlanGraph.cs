namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanGraph
{
    private const double CardWidth = 200;
    private const double CardHeight = 58;
    private const double HorizontalGap = 84;
    private const double VerticalGap = 14;
    private const double Margin = 12;
    private const double MinScale = 0.8;

    private readonly List<PlanCard> cards = [];

    private readonly List<PlanEdge> edges = [];

    private int row;

    public PlanGraph(PlanNode root)
    {
        Place(root, 0);
        Width = cards.Max(static x => x.X) + CardWidth + Margin;
        Height = cards.Max(static x => x.Y) + CardHeight + Margin;
    }

    [DataMember]
    public IReadOnlyList<PlanCard> Cards => cards;

    [DataMember]
    public IReadOnlyList<PlanEdge> Edges => edges;

    [DataMember]
    public double Width { get; }

    [DataMember]
    public double Height { get; }

    [DataMember]
    public double MinWidth => Width * MinScale;

    private PlanCard Place(PlanNode node, int depth)
    {
        var card = new PlanCard(node, Margin + (depth * (CardWidth + HorizontalGap)), Margin + (row * (CardHeight + VerticalGap)), CardWidth, CardHeight);
        cards.Add(card);
        for (var i = 0; i < node.Children.Count; i++)
        {
            if (i > 0)
            {
                row++;
            }

            edges.Add(new PlanEdge(card, Place(node.Children[i], depth + 1), HorizontalGap));
        }

        return card;
    }
}
