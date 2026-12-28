namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Runtime.Serialization;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal abstract class ResultTab : NotifyPropertyChangedObject
{
    private readonly Lock sync = new();

    private List<Action>? pendingChanges = [];

    protected ResultTab(string title)
    {
        Title = title;
    }

    [DataMember]
    public string Title { get; set => SetProperty(ref field, value); }

    [DataMember]
    public bool IsSelected { get; set => SetProperty(ref field, value); }

    [DataMember]
    public virtual XamlFragment? Layout => null;

    [DataMember]
    public virtual bool CanCopy => false;

    [DataMember]
    public bool IsReady
    {
        get => pendingChanges is null;
        set
        {
            if (value)
            {
                ApplyPendingChanges();
            }
        }
    }

    public void NotifySelected()
    {
        if (IsSelected)
        {
            RaiseNotifyPropertyChangedEvent(nameof(IsSelected));
        }
    }

    protected void Read(Action read)
    {
        lock (sync)
        {
            read();
        }
    }

    public void Change(Action change)
    {
        lock (sync)
        {
            if (pendingChanges is null)
            {
                change();
            }
            else
            {
                pendingChanges.Add(change);
            }
        }
    }

    private void ApplyPendingChanges()
    {
        lock (sync)
        {
            foreach (var change in pendingChanges ?? [])
            {
                change();
            }

            pendingChanges = null;
        }
    }
}
