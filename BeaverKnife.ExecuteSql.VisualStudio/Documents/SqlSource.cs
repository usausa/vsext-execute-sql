namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

internal sealed class SqlSource
{
    private readonly int startLine;

    private readonly int startColumn;

    public SqlSource(string path, string text, int startLine, int startColumn)
    {
        Path = path;
        Text = text;
        this.startLine = startLine;
        this.startColumn = startColumn;
    }

    public string Path { get; }

    public string Text { get; }

    public FileLocation GetLocation(int line, int column) =>
        new(Path, startLine + line - 1, line == 1 ? startColumn + column - 1 : column);
}
