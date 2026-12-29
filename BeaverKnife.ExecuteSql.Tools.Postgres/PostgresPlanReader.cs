namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;
using BeaverKnife.ExecuteSql.Tools.Plans;

internal static class PostgresPlanReader
{
    private const string Format = "postgres-json";

    private const int MaxDepth = 990;

    public static IReadOnlyList<PlanEvent> Read(ExecutionUnit unit, PlanMode mode, string text)
    {
        using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = MaxDepth });
        return document.RootElement.EnumerateArray()
            .Where(static x => x.ValueKind == JsonValueKind.Object)
            .Select(x => new PlanEvent(mode, Format, $"[{x.GetRawText()}]", CreateStatement(unit, x)))
            .ToList();
    }

    private static PlanStatement CreateStatement(ExecutionUnit unit, JsonElement query)
    {
        var node = new PostgresPlanNode(query.GetProperty("Plan"), 1);
        PostgresPlanUsage.Separate(node);
        var root = PostgresPlanOperator.Create(node);
        return new PlanStatement(unit.Code, unit.Keyword, root)
        {
            Cost = root.Cost,
            ElapsedMs = query.FindNumber("Execution Time"),
            PlanningMs = query.FindNumber("Planning Time"),
            Properties = [.. CreateSettings(query), .. CreateJit(query), .. query.FindAll("Triggers").Select(CreateTrigger)]
        };
    }

    private static IEnumerable<PlanProperty> CreateSettings(JsonElement query) =>
        query.TryGetProperty("Settings", out var settings) ? settings.EnumerateObject().Select(static x => new PlanProperty(x.Name, x.Value.FormatText())) : [];

    private static IEnumerable<PlanProperty> CreateJit(JsonElement query)
    {
        if (query.TryGetProperty("JIT", out var jit) && jit.TryGetProperty("Timing", out var timing))
        {
            yield return new PlanProperty("JIT", $"{timing.FindText("Total")} ms (functions: {jit.FindText("Functions")})");
        }
    }

    private static PlanProperty CreateTrigger(JsonElement trigger) =>
        new($"Trigger '{trigger.FindText("Constraint Name") ?? trigger.FindText("Trigger Name")}' on '{trigger.FindText("Relation")}'", $"{trigger.FindText("Time")} ms (calls: {trigger.FindText("Calls")})");
}
