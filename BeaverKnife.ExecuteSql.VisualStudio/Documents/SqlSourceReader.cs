namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;

using SqlPosition = BeaverKnife.ExecuteSql.Core.Syntax.TextPosition;

internal static class SqlSourceReader
{
    public static async Task<(SqlSource? Source, string? Error)> ReadAsync(OpenDocuments documents, IClientContext context)
    {
        if ((ActiveEditor.Find(context) is { IsSql: true } active) && !await documents.IsOpenAsync(active.FilePath).ConfigureAwait(false))
        {
            return (null, $"'{Path.GetFileName(active.FilePath)}' was renamed. Close the file and open it again to execute it.");
        }

        if (FindEditor(context, out var error) is not { } editor)
        {
            return (null, error);
        }

        var document = await documents.ReadAsync(editor.FilePath, editor.TextVersion, editor.HasSelection).ConfigureAwait(false);
        if (document is null)
        {
            return (null, $"The text of '{Path.GetFileName(editor.FilePath)}' could not be read. Execute it again.");
        }

        List<(int Offset, int Length)> selections = editor.HasSelection ? [.. editor.Ranges.Select(document.GetSpan)] : [];
        var source = Read(editor.FilePath, document.Text, selections, out error);
        return (source, error);
    }

    public static ActiveEditor? FindEditor(IClientContext context, out string? error)
    {
        error = null;
        if (ActiveEditor.Find(context) is not { IsSql: true } editor)
        {
            error = "Open a '.sql' file and try again.";
            return null;
        }

        if (!editor.IsSelected)
        {
            var selectedName = Path.GetFileName(editor.SelectedPath);
            error = $"'{selectedName}' is selected, but the active editor is '{Path.GetFileName(editor.FilePath)}'. Click the SQL and try again. If '{selectedName}' was renamed, close it and open it again.";
            return null;
        }

        return editor;
    }

    internal static SqlSource? Read(string path, string text, IReadOnlyList<(int Offset, int Length)> selections, out string? error)
    {
        error = null;
        if (selections.Count > 1)
        {
            error = "There are two or more selections. Select one range, or clear the selection to execute the whole file.";
            return null;
        }

        if ((selections is not [(var offset, var length)]) || (length == 0))
        {
            return new SqlSource(path, text, 1, 1);
        }

        var selected = text.Substring(offset, length);
        if (String.IsNullOrWhiteSpace(selected))
        {
            error = "The selection has only white space. Clear the selection to execute the whole file.";
            return null;
        }

        var (line, column) = SqlPosition.ToLineColumn(text, offset);
        return new SqlSource(path, selected, line, column);
    }
}
