namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Plans;

internal static class PlanReader
{
    public static PlanStatement ReadStatement(JsonElement element) => new(element.ReadString("text"), element.ReadString("type"), ReadOperator(element.ReadObject("root")))
    {
        Cost = element.FindDouble("cost"),
        ElapsedMs = element.FindDouble("elapsedMs"),
        CpuMs = element.FindDouble("cpuMs"),
        PlanningMs = element.FindDouble("planningMs"),
        Properties = ReadProperties(element),
        Warnings = ReadStrings(element, "warnings"),
        Suggestions = element.FindList("suggestions", static x => new PlanSuggestion(x.ReadString("text"), x.FindString("sql"))) ?? []
    };

    private static PlanOperator ReadOperator(JsonElement element) => new(element.ReadInt32("id"), ProtocolNames.PlanKinds.Find(element.ReadString("kind")) ?? PlanKind.Other, element.ReadString("name"))
    {
        Detail = element.FindString("detail"),
        Role = element.FindString("role"),
        Target = element.FindObject("object") is { } value ? ReadPlanObject(value) : null,
        Condition = element.FindString("condition"),
        EstimatedRows = element.FindDouble("estimatedRows"),
        ActualRows = element.FindDouble("actualRows"),
        Loops = element.FindDouble("loops"),
        Cost = element.FindDouble("cost"),
        SelfCost = element.FindDouble("selfCost"),
        ElapsedMs = element.FindDouble("elapsedMs"),
        SelfMs = element.FindDouble("selfMs"),
        CpuMs = element.FindDouble("cpuMs"),
        LogicalReads = element.FindDouble("logicalReads"),
        PhysicalReads = element.FindDouble("physicalReads"),
        Workers = element.FindInt32("workers"),
        Warnings = ReadStrings(element, "warnings"),
        Properties = ReadProperties(element),
        Children = element.FindList("children", ReadOperator) ?? []
    };

    private static PlanObject ReadPlanObject(JsonElement element) => new()
    {
        Schema = element.FindString("schema"),
        Table = element.FindString("table"),
        Index = element.FindString("index"),
        Alias = element.FindString("alias")
    };

    private static List<PlanProperty> ReadProperties(JsonElement element) =>
        element.FindObject("properties")?.EnumerateObject().Select(static x => new PlanProperty(x.Name, x.Value.GetString()!)).ToList() ?? [];

    private static List<string> ReadStrings(JsonElement element, string key) =>
        element.FindList(key, static x => x.GetString()!) ?? [];
}
