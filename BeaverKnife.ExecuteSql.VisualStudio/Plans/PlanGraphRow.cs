namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanGraphRow
{
    public const double Height = 72;

    [DataMember]
    public List<PlanCard> Cards { get; } = [];

    [DataMember]
    public List<PlanLine> Lines { get; } = [];

    [DataMember]
    public List<string> Arrows { get; } = [];
}
