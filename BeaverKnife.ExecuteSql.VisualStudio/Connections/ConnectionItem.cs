namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using System.Runtime.Serialization;

using BeaverKnife.ExecuteSql.Core.Configuration;

[DataContract]
internal sealed class ConnectionItem
{
    public ConnectionItem(ConnectionSettings connection)
    {
        Name = connection.Name;
        Title = $"{connection.Name} ({connection.Provider.DisplayName})";
        Target = ConnectionDescription.Create(connection.ConnectionString);
    }

    public string Name { get; }

    [DataMember]
    public string Title { get; }

    [DataMember]
    public string Target { get; }
}
