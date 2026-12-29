namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanColumns
{
    private readonly PlanNode[] nodes;

    public PlanColumns(PlanNode root, bool isTime)
    {
        nodes = root.Enumerate().ToArray();
        PercentageTitle = isTime ? "Time %" : "Cost %";
        Time = GetWidth(80, static x => x.Time);
        Percentage = GetWidth(130, static x => x.Percentage);
        EstimatedRows = GetWidth(85, static x => x.EstimatedRows);
        ActualRows = GetWidth(85, static x => x.ActualRows);
        Factor = GetWidth(65, static x => x.Factor);
        Loops = GetWidth(65, static x => x.Loops);
        Reads = GetWidth(75, static x => x.Reads);
    }

    [DataMember]
    public string PercentageTitle { get; }

    [DataMember]
    public double Time { get; }

    [DataMember]
    public double Percentage { get; }

    [DataMember]
    public double EstimatedRows { get; }

    [DataMember]
    public double ActualRows { get; }

    [DataMember]
    public double Factor { get; }

    [DataMember]
    public double Loops { get; }

    [DataMember]
    public double Reads { get; }

    private double GetWidth(double width, Func<PlanNode, string> getText) => Array.Exists(nodes, x => getText(x).Length > 0) ? width : 0;
}
