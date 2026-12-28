namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.RpcContracts.OpenDocument;

internal static class EditorFocus
{
    public static async Task RestoreAsync(IClientContext context, CancellationToken cancellationToken)
    {
        if (ActiveEditor.Find(context) is not { IsSelected: true, Ranges: [var range, ..] } editor)
        {
            return;
        }

        var options = new OpenDocumentOptions(selection: range, activate: true);
        await context.Extensibility.Documents().OpenDocumentAsync(DocumentUri.Create(editor.FilePath), options, cancellationToken).ConfigureAwait(false);
    }
}
