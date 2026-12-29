namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Plans;

internal static class PlanWriter
{
    public static void WriteContent(Utf8JsonWriter json, PlanStatement statement)
    {
        json.WriteString("text", statement.Text);
        json.WriteString("type", statement.Type);
        json.WriteOptionalNumber("cost", statement.Cost);
        json.WriteOptionalNumber("elapsedMs", statement.ElapsedMs);
        json.WriteOptionalNumber("cpuMs", statement.CpuMs);
        json.WriteOptionalNumber("planningMs", statement.PlanningMs);
        WriteProperties(json, statement.Properties);
        WriteStrings(json, "warnings", statement.Warnings);
        WriteSuggestions(json, statement.Suggestions);
        json.WritePropertyName("root");
        WriteOperator(json, statement.Root);
    }

    private static void WriteSuggestions(Utf8JsonWriter json, IReadOnlyList<PlanSuggestion> suggestions)
    {
        if (suggestions.Count == 0)
        {
            return;
        }

        json.WriteStartArray("suggestions");
        foreach (var suggestion in suggestions)
        {
            json.WriteStartObject();
            json.WriteString("text", suggestion.Text);
            json.WriteOptionalString("sql", suggestion.Sql);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteOperator(Utf8JsonWriter json, PlanOperator value)
    {
        json.WriteStartObject();
        json.WriteNumber("id", value.Id);
        json.WriteString("kind", ProtocolNames.PlanKinds.GetName(value.Kind));
        json.WriteString("name", value.Name);
        json.WriteOptionalString("detail", value.Detail);
        json.WriteOptionalString("role", value.Role);
        WriteTarget(json, value.Target);
        json.WriteOptionalString("condition", value.Condition);
        json.WriteOptionalNumber("estimatedRows", value.EstimatedRows);
        json.WriteOptionalNumber("actualRows", value.ActualRows);
        json.WriteOptionalNumber("loops", value.Loops);
        json.WriteOptionalNumber("cost", value.Cost);
        json.WriteOptionalNumber("selfCost", value.SelfCost);
        json.WriteOptionalNumber("elapsedMs", value.ElapsedMs);
        json.WriteOptionalNumber("selfMs", value.SelfMs);
        json.WriteOptionalNumber("cpuMs", value.CpuMs);
        json.WriteOptionalNumber("logicalReads", value.LogicalReads);
        json.WriteOptionalNumber("physicalReads", value.PhysicalReads);
        json.WriteOptionalNumber("workers", value.Workers);
        WriteStrings(json, "warnings", value.Warnings);
        WriteProperties(json, value.Properties);
        WriteChildren(json, value.Children);
        json.WriteEndObject();
    }

    private static void WriteTarget(Utf8JsonWriter json, PlanObject? value)
    {
        if (value is null)
        {
            return;
        }

        json.WriteStartObject("object");
        json.WriteOptionalString("schema", value.Schema);
        json.WriteOptionalString("table", value.Table);
        json.WriteOptionalString("index", value.Index);
        json.WriteOptionalString("alias", value.Alias);
        json.WriteEndObject();
    }

    private static void WriteChildren(Utf8JsonWriter json, IReadOnlyList<PlanOperator> children)
    {
        if (children.Count == 0)
        {
            return;
        }

        json.WriteStartArray("children");
        foreach (var child in children)
        {
            WriteOperator(json, child);
        }

        json.WriteEndArray();
    }

    private static void WriteProperties(Utf8JsonWriter json, IReadOnlyList<PlanProperty> properties)
    {
        if (properties.Count == 0)
        {
            return;
        }

        json.WriteStartObject("properties");
        foreach (var property in properties)
        {
            json.WriteString(property.Name, property.Value);
        }

        json.WriteEndObject();
    }

    private static void WriteStrings(Utf8JsonWriter json, string key, IReadOnlyList<string> values)
    {
        if (values.Count == 0)
        {
            return;
        }

        json.WriteStartArray(key);
        foreach (var value in values)
        {
            json.WriteStringValue(value);
        }

        json.WriteEndArray();
    }
}
