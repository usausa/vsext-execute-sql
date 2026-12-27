namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class MessageTab : ResultTab
{
    public MessageTab()
        : base("Messages")
    {
        IsSelected = true;
    }

    [DataMember]
    public ObservableList<MessageRow> Rows { get; } = [];
}
