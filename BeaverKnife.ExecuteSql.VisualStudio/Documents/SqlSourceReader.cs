namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;

using SqlPosition = BeaverKnife.ExecuteSql.Core.Syntax.TextPosition;

internal static class SqlSourceReader
{
    public static async Task<(SqlSource? Source, string? Error)> ReadAsync(OpenDocuments documents, IClientContext context)
    {
        if (ActiveEditor.Find(context) is not { IsSql: true } editor)
        {
            return (null, "Open a '.sql' file to execute.");
        }

        var name = Path.GetFileName(editor.FilePath);
        if (!await documents.IsOpenAsync(editor.FilePath).ConfigureAwait(false))
        {
            return (null, $"'{name}' was renamed. Close the file and open it again to execute it.");
        }

        if (!editor.IsSelected)
        {
            var selectedName = Path.GetFileName(editor.SelectedPath);
            return (null, $"'{selectedName}' is selected, but the active editor is '{name}'. Click the SQL and execute it again. If '{selectedName}' was renamed, close it and open it again.");
        }

        var document = await documents.ReadAsync(editor.FilePath, editor.TextVersion, editor.HasSelection).ConfigureAwait(false);
        if (document is null)
        {
            return (null, $"The text of '{name}' could not be read. Execute it again.");
        }

        List<(int Offset, int Length)> selections = editor.HasSelection ? [.. editor.Ranges.Select(document.GetSpan)] : [];
        var source = Read(editor.FilePath, document.Text, selections, out var error);
        return (source, error);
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
