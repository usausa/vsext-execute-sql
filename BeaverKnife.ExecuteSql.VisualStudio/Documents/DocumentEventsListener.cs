namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using BeaverKnife.ExecuteSql.VisualStudio.Connections;

using Microsoft.VisualStudio.RpcContracts.Documents;

internal sealed class DocumentEventsListener : IDocumentEventsListener
{
    private readonly OpenDocuments documents;

    private readonly ConnectionList connections;

    private readonly ConfigurationLocator locator;

    public DocumentEventsListener(OpenDocuments documents, ConnectionList connections, ConfigurationLocator locator)
    {
        this.documents = documents;
        this.connections = connections;
        this.locator = locator;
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

    public async Task ShownAsync(DocumentEventArgs e, CancellationToken token)
    {
        connections.Refresh(await locator.GetDirectoryAsync(e.Moniker.LocalPath).ConfigureAwait(false));
    }

    public Task HiddenAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;
}
