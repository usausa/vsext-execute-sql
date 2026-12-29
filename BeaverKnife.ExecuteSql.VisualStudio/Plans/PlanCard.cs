namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanCard
{
    public PlanCard(PlanNode node, double x, double y, double width, double height)
    {
        Node = node;
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    [DataMember]
    public PlanNode Node { get; }

    [DataMember]
    public double X { get; }

    [DataMember]
    public double Y { get; }

    [DataMember]
    public double Width { get; }

    [DataMember]
    public double Height { get; }
}
