namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.RpcContracts.OpenDocument;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

internal static class EditorFocus
{
    public static async Task RestoreAsync(IClientContext context, CancellationToken cancellationToken)
    {
        using var view = await context.GetActiveTextViewAsync(cancellationToken).ConfigureAwait(false);
        if (view is null)
        {
            return;
        }

        var (startLine, startColumn) = GetPosition(view.Selection.Extent.Start);
        var (endLine, endColumn) = GetPosition(view.Selection.Extent.End);
        var options = new OpenDocumentOptions(selection: new TextRange(startLine, startColumn, endLine, endColumn), activate: true);
        await context.Extensibility.Documents().OpenTextDocumentAsync(view.Document.Uri, options, cancellationToken).ConfigureAwait(false);
    }

    private static (int Line, int Column) GetPosition(TextPosition position)
    {
        var line = position.GetContainingLine();
        return (line.LineNumber, position.Offset - line.Text.Start.Offset);
    }
}
