namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanNote
{
    public PlanNote(string icon, string text)
    {
        Icon = $"KnownMonikers.{icon}";
        Text = text;
    }

    [DataMember]
    public string Icon { get; }

    [DataMember]
    public string Text { get; }
}
