namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

internal sealed record FileLocation(string Path, int Line, int Column)
{
    public Uri ToUri()
    {
        var path = Path.Replace("%", "%25", StringComparison.Ordinal).Replace("#", "%23", StringComparison.Ordinal);
        return new Uri(Uri.UriSchemeFile + ":" + path);
    }
}
