namespace BeaverKnife.ExecuteSql.Tools.Output;

internal static class OutputFormats
{
    public const string Table = "table";

    public const string Csv = "csv";

    public const string Tsv = "tsv";

    public const string Json = "json";

    public const string Ndjson = "ndjson";

    public static string[] All => [Table, Csv, Tsv, Json, Ndjson];
}
