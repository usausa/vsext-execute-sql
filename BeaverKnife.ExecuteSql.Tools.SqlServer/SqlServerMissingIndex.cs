namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;
using System.Xml.Linq;

using BeaverKnife.ExecuteSql.Core.Plans;

internal static class SqlServerMissingIndex
{
    private const int MaxNameLength = 128;

    public static IEnumerable<PlanSuggestion> CreateSuggestions(XElement group, string database)
    {
        var impact = Math.Round(group.FindNumber("Impact") ?? 0).ToString(CultureInfo.InvariantCulture);
        foreach (var index in group.FindAll("MissingIndex"))
        {
            var schema = index.FindName("Schema") ?? string.Empty;
            var table = index.FindTable() ?? string.Empty;
            List<string> keys = [.. GetColumns(index, "EQUALITY"), .. GetColumns(index, "INEQUALITY")];
            var included = GetColumns(index, "INCLUDE").ToList();
            var other = (index.FindName("Database") is { } value) && !table.StartsWith('#') && !value.Equals(database, StringComparison.OrdinalIgnoreCase) ? $"{Quote(value)}." : string.Empty;
            yield return new PlanSuggestion(
                $"Add an index to '{schema}.{table}' {FormatColumns(keys, included)}. It can reduce the cost by {impact}%.",
                $"CREATE INDEX {Quote(CreateName(table, keys))} ON {other}{Quote(schema)}.{Quote(table)} {FormatColumns(keys.ConvertAll(Quote), included.ConvertAll(Quote))};");
        }
    }

    private static IEnumerable<string> GetColumns(XElement index, string usage) => index.FindAll("ColumnGroup")
        .Where(x => x.FindText("Usage") == usage)
        .SelectMany(static x => x.FindAll("Column"))
        .Select(static x => x.FindName("Name") ?? string.Empty);

    private static string FormatColumns(IEnumerable<string> keys, List<string> included) =>
        $"({String.Join(", ", keys)}){(included.Count == 0 ? string.Empty : $" INCLUDE ({String.Join(", ", included)})")}";

    private static string CreateName(string table, IEnumerable<string> keys)
    {
        var name = $"IX_{table}_{String.Join('_', keys)}";
        return name.Length > MaxNameLength ? name[..MaxNameLength] : name;
    }

    private static string Quote(string name) => $"[{name.Replace("]", "]]", StringComparison.Ordinal)}]";
}
