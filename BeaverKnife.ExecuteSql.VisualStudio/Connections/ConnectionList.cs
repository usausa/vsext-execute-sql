namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Configuration;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class ConnectionList
{
    private readonly Lock sync = new();

    public Action<ConfigurationError>? SaveFailed { get; set; }

    [DataMember]
    public ObservableList<ConnectionChoices> Choices { get; } = [];

    public void Refresh(string sqlPath)
    {
        Show(ConfigurationLoader.Load(sqlPath, []));
    }

    public void Show(ConnectionConfiguration? configuration)
    {
        lock (sync)
        {
            if (configuration is null)
            {
                Choices.Clear();
                return;
            }

            var choices = new ConnectionChoices(configuration, Save);
            if ((Choices is [var current]) && current.Update(choices))
            {
                return;
            }

            Choices.Clear();
            Choices.Add(choices);
        }
    }

    private bool Save(string directory, string name)
    {
        if (SelectionWriter.Write(directory, name) is not { } error)
        {
            return true;
        }

        SaveFailed?.Invoke(error);
        return false;
    }
}
