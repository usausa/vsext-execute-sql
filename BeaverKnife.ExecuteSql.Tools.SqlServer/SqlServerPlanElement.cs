namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;
using System.Xml.Linq;

internal static class SqlServerPlanElement
{
    private static readonly XNamespace Namespace = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";

    private const int TemporaryNameLength = 128;

    private const int TemporarySuffixLength = 12;

    public static bool Is(this XElement element, params ReadOnlySpan<string> names) => names.Contains(element.Name.LocalName);

    public static XElement? Find(this XElement element, string name) => element.Element(Namespace + name);

    public static IEnumerable<XElement> FindAll(this XElement element, string name) => element.Elements(Namespace + name);

    public static string? FindText(this XElement element, string name) => element.Attribute(name)?.Value;

    public static string? FindName(this XElement element, string name) => element.FindText(name) is { } value ? Unquote(value) : null;

    public static string? FindTable(this XElement element) => element.FindName("Table") is { } value ? TrimTable(value) : null;

    public static double? FindNumber(this XElement element, string name) =>
        Double.TryParse(element.FindText(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    public static bool IsTrue(this XElement element, string name) => element.FindText(name) is "1" or "true";

    private static string TrimTable(string name) =>
        (name.Length == TemporaryNameLength) && name.StartsWith('#') && !name.StartsWith("##", StringComparison.Ordinal) ? name[..^TemporarySuffixLength].TrimEnd('_') : name;

    private static string Unquote(string value) =>
        value.StartsWith('[') && value.EndsWith(']') ? value[1..^1].Replace("]]", "]", StringComparison.Ordinal) : value;
}
