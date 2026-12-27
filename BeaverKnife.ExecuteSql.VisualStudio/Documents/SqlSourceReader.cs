namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility.Editor;

using SqlPosition = BeaverKnife.ExecuteSql.Core.Syntax.TextPosition;

internal static class SqlSourceReader
{
    private const string Extension = ".sql";

    public static SqlSource? Read(ITextViewSnapshot? view, out string? error)
    {
        if ((view is null) || !IsSql(view.Document.Uri))
        {
            error = "Open a '.sql' file to execute.";
            return null;
        }

        var selections = view.Selections.Select(static x => (x.Extent.Start.Offset, x.Extent.Length)).ToList();
        return Read(view.Document.Uri.LocalPath, view.Document.Text.CopyToString(), selections, out error);
    }

    internal static SqlSource? Read(string path, string text, IReadOnlyList<(int Offset, int Length)> selections, out string? error)
    {
        error = null;
        if (selections.Count > 1)
        {
            error = "There are two or more selections. Select one range, or clear the selection to execute the whole file.";
            return null;
        }

        if (selections is not [(var offset, var length)] || (length == 0))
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

    private static bool IsSql(Uri uri) =>
        uri.IsFile && uri.LocalPath.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);
}
