namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Configuration;

using Microsoft.VisualStudio.Extensibility.UI;

[DataContract]
internal sealed class ConnectionList
{
    private readonly Lock sync = new();

    public Action<ConfigurationError>? SaveFailed { get; set; }

    public Action<string>? Warned { get; set; }

    [DataMember]
    public ObservableList<ConnectionChoices> Choices { get; } = [];

    public void Refresh(string directory)
    {
        Show(ConfigurationLoader.Load(directory, []));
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
        var (error, isCreated) = SelectionSaver.Save(directory, name);
        if (error is not null)
        {
            SaveFailed?.Invoke(error);
            return false;
        }

        if (isCreated)
        {
            _ = WarnAsync(directory);
        }

        return true;
    }

    private async Task WarnAsync(string directory)
    {
        if (await SelectionSaver.FindWarningAsync(directory).ConfigureAwait(false) is { } text)
        {
            Warned?.Invoke(text);
        }
    }
}
