namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using System.Runtime.Serialization;

[DataContract]
internal sealed class PlanNote
{
    public PlanNote(string icon, string text, string? copyText = null)
    {
        Icon = $"KnownMonikers.{icon}";
        Text = text;
        CopyText = copyText;
    }

    [DataMember]
    public string Icon { get; }

    [DataMember]
    public string Text { get; }

    [DataMember]
    public string? CopyText { get; }
}
