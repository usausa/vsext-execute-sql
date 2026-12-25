namespace BeaverKnife.ExecuteSql.Schemas;

using LateApexEarlySpeed.Json.Schema;

internal static class SchemaValidator
{
    public const string CliResult = "cli-result.schema.json";

    public const string Configuration = "execute-sql.schema.json";

    public static IReadOnlyList<string> Validate(string fileName, string json) =>
        new JsonValidator(Read(fileName)).Validate(json).ValidationErrors.Select(static x => $"{x.InstanceLocation} {x.Keyword}: {x.ErrorMessage}").ToList();

    public static string Read(string fileName) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Schemas", fileName));
}
