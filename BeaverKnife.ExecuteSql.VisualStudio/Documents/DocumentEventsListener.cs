namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using BeaverKnife.ExecuteSql.VisualStudio.Connections;

using Microsoft.VisualStudio.RpcContracts.Documents;

internal sealed class DocumentEventsListener : IDocumentEventsListener
{
    private readonly OpenDocuments documents;

    private readonly ConnectionList connections;

    public DocumentEventsListener(OpenDocuments documents, ConnectionList connections)
    {
        this.documents = documents;
        this.connections = connections;
    }

    public void Dispose()
    {
    }

    public Task OpenedAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task ClosedAsync(DocumentEventArgs e, CancellationToken token)
    {
        documents.Closed(e.Moniker.LocalPath);
        return Task.CompletedTask;
    }

    public Task RenamedAsync(RenamedDocumentEventArgs e, CancellationToken token)
    {
        documents.Closed(e.OldMoniker.LocalPath);
        return Task.CompletedTask;
    }

    public Task SavingAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task SavedAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task ShownAsync(DocumentEventArgs e, CancellationToken token)
    {
        connections.Refresh(e.Moniker.LocalPath);
        return Task.CompletedTask;
    }

    public Task HiddenAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;
}
