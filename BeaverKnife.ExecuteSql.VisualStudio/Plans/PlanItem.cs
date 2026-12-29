namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanItem
{
    public PlanItem(string name, string value)
    {
        Name = name;
        Value = value;
    }

    [DataMember]
    public string Name { get; }

    [DataMember]
    public string Value { get; }
}
