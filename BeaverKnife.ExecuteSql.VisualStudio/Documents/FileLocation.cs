namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

internal sealed record FileLocation(string Path, int Line, int Column)
{
    public Uri ToUri() => DocumentUri.Create(Path);
}
