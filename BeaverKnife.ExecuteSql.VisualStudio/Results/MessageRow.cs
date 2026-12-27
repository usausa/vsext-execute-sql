namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Globalization;
using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.VisualStudio.Documents;

[DataContract]
internal sealed class MessageRow
{
    public MessageRow(MessageKind kind, string text, FileLocation? location = null)
    {
        Kind = kind;
        Text = text;
        Location = location;
    }

    public MessageKind Kind { get; }

    public FileLocation? Location { get; }

    [DataMember]
    public string Icon => Kind switch
    {
        MessageKind.Error => "KnownMonikers.StatusError",
        MessageKind.Warning => "KnownMonikers.StatusWarning",
        _ => "KnownMonikers.StatusInformation"
    };

    [DataMember]
    public string Position => Location is null ? string.Empty : String.Create(CultureInfo.InvariantCulture, $"{Location.Line}, {Location.Column}");

    [DataMember]
    public string Text { get; }
}
