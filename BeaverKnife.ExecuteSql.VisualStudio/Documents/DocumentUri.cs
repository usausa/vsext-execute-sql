namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using System.Globalization;

using Microsoft.VisualStudio.RpcContracts.Documents;

internal static class DocumentUri
{
    private const string VersionQuery = "?" + DocumentSnapshot.DocumentVersionUriQueryPartName + "=";

    public static Uri Create(string path) => Create(path, string.Empty);

    public static Uri Create(string path, int version) =>
        Create(path, String.Create(CultureInfo.InvariantCulture, $"{VersionQuery}{version}"));

    public static int? GetVersion(Uri uri)
    {
        var query = uri.Query;
        return query.StartsWith(VersionQuery, StringComparison.Ordinal) && Int32.TryParse(query.AsSpan(VersionQuery.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            ? version
            : null;
    }

    private static Uri Create(string path, string query)
    {
        var text = path.Replace("%", "%25", StringComparison.Ordinal).Replace("#", "%23", StringComparison.Ordinal);
        return new UriBuilder(Uri.UriSchemeFile + ":" + text) { Query = query }.Uri;
    }
}
