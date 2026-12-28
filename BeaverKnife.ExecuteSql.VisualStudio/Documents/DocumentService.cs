namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.RpcContracts.Documents;

internal sealed class DocumentService : IDocumentService
{
    private readonly VisualStudioExtensibility extensibility;

    public DocumentService(VisualStudioExtensibility extensibility)
    {
        this.extensibility = extensibility;
    }

    public async Task<int?> FindVersionAsync(string path)
    {
        var document = await extensibility.Documents().GetOpenDocumentAsync(DocumentUri.Create(path), CancellationToken.None).ConfigureAwait(false);
        return document is { IsInitialized: true } ? DocumentUri.GetVersion(document.Moniker) : null;
    }

    public async Task<DocumentText?> RequestAsync(string path, int version)
    {
        var document = new DocumentSnapshot(DocumentUri.Create(path, version), true, false, true);
        var snapshot = await extensibility.Documents().GetTextDocumentSnapshotAsync(document, CancellationToken.None).ConfigureAwait(false);
        return snapshot is null
            ? null
            : new DocumentText(snapshot.Uri.LocalPath, snapshot.Text.CopyToString(), [.. snapshot.Lines.Select(static x => x.Text.Start.Offset)]);
    }
}
