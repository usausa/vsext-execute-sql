namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Globalization;
using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;
using BeaverKnife.ExecuteSql.Tools.Plans;

internal static class MySqlJsonReader
{
    private const string Format = "mysql-json";

    private const string QueryBlock = "query_block";

    private const string Subqueries = "_subqueries";

    private const string MaterializedSubquery = "materialized_from_subquery";

    private const int MaxDepth = 990;

    public static PlanEvent? Read(ExecutionUnit unit, string text)
    {
        using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = MaxDepth, CommentHandling = JsonCommentHandling.Skip });
        if (!document.RootElement.TryGetProperty(QueryBlock, out var block))
        {
            return null;
        }

        var children = ReadParts(block, null).ToList();
        var root = new PlanOperator(0, PlanKind.Modify, unit.Keyword == "DELETE" ? "Delete" : "Update")
        {
            Target = children.SelectMany(static x => x.Enumerate()).Select(static x => x.Target).FirstOrDefault(static x => x is not null) is { } target ? new PlanObject { Table = target.Table } : null,
            Children = children
        };
        var cost = ReadCost(block, "query_cost");
        var id = 0;
        return new PlanEvent(PlanMode.Estimated, Format, text, new PlanStatement(unit.Code, unit.Keyword, Complete(root, cost is not null, ref id)) { Cost = cost });
    }

    private static PlanOperator Complete(PlanOperator value, bool hasCost, ref int id)
    {
        var number = id++;
        var children = new List<PlanOperator>();
        foreach (var child in value.Children)
        {
            children.Add(Complete(child, hasCost, ref id));
        }

        return value with { Id = number, Cost = hasCost ? value.Cost : null, SelfCost = hasCost ? value.SelfCost : null, Children = children };
    }

    private static IEnumerable<PlanOperator> ReadParts(JsonElement element, string? role) => element.EnumerateObject().SelectMany(x => ReadPart(x, role));

    private static IEnumerable<PlanOperator> ReadPart(JsonProperty part, string? role) => part.Name switch
    {
        QueryBlock => ReadParts(part.Value, FormatRole(part.Value.FindText("select_id"), role)),
        "message" => [new PlanOperator(0, PlanKind.Constant, part.Value.FormatText()) { Role = role }],
        "table" => [CreateTable(part.Value, role)],
        "nested_loop" => [new PlanOperator(0, PlanKind.Join, "Nested loop join") { Role = role, Children = part.Value.EnumerateArray().SelectMany(static x => ReadParts(x, null)).ToList() }],
        "ordering_operation" => CreateStep(part.Value, PlanKind.Sort, "Sort", role),
        "grouping_operation" => CreateStep(part.Value, PlanKind.Aggregate, "Group", role),
        "duplicates_removal" => CreateStep(part.Value, PlanKind.Aggregate, "Remove duplicates", role),
        "windowing" => CreateStep(part.Value, PlanKind.Aggregate, "Window", role),
        "buffer_result" => CreateStep(part.Value, PlanKind.Materialize, "Temporary table", role),
        "union_result" => CreateSet(part.Value, "Union", role),
        "intersect_result" => CreateSet(part.Value, "Intersect", role),
        "except_result" => CreateSet(part.Value, "Except", role),
        _ => ReadSubqueries(part)
    };

    private static string? FormatRole(string? id, string? role)
    {
        if (id is null)
        {
            return role;
        }

        return role is null ? $"Select #{id}" : $"Select #{id} ({role})";
    }

    private static PlanOperator CreateTable(JsonElement table, string? role)
    {
        var access = table.FindText("access_type");
        var (kind, name) = access switch
        {
            "ALL" => (PlanKind.TableScan, "Table scan"),
            "index" => (PlanKind.IndexScan, "Index scan"),
            "range" => (PlanKind.IndexSeek, "Index range scan"),
            "index_merge" => (PlanKind.IndexSeek, "Index merge"),
            "fulltext" => (PlanKind.IndexSeek, "Full-text index search"),
            _ => (PlanKind.IndexSeek, "Index lookup")
        };
        var cost = ReadCost(table, "read_cost") + ReadCost(table, "eval_cost");
        return new PlanOperator(0, kind, name)
        {
            Detail = table.FindText("message"),
            Role = role,
            Target = new PlanObject { Table = table.FindText("table_name"), Index = table.FindText("key") },
            Condition = table.FindText("attached_condition") is { } condition ? PlanCondition.TrimParentheses(condition, SqlSyntax.MySql) : null,
            EstimatedRows = ReadNumber(table, "rows_examined_per_scan") * ReadNumber(table, "filtered") / 100,
            Cost = cost,
            SelfCost = cost,
            Properties = table.EnumerateObject().Where(static x => !IsSubquery(x.Name)).Select(static x => new PlanProperty(x.Name, x.Value.FormatText())).ToList(),
            Children = table.EnumerateObject().SelectMany(ReadSubqueries).ToList()
        };
    }

    private static double? ReadCost(JsonElement element, string name) => element.TryGetProperty("cost_info", out var cost) ? ReadNumber(cost, name) : null;

    private static double? ReadNumber(JsonElement element, string name) =>
        Double.TryParse(element.FindText(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static bool IsSubquery(string name) => (name == MaterializedSubquery) || name.EndsWith(Subqueries, StringComparison.Ordinal);

    private static IEnumerable<PlanOperator> ReadSubqueries(JsonProperty part)
    {
        if (!IsSubquery(part.Name))
        {
            return [];
        }

        return part.Name == MaterializedSubquery
            ? ReadParts(part.Value, "materialized")
            : part.Value.EnumerateArray().SelectMany(x => ReadParts(x, $"{part.Name[..^Subqueries.Length].Replace('_', ' ')} subquery"));
    }

    private static IEnumerable<PlanOperator> CreateStep(JsonElement step, PlanKind kind, string name, string? role)
    {
        if ((kind == PlanKind.Sort) && (step.FindText("using_filesort") == "false"))
        {
            return ReadParts(step, role);
        }

        return
        [
            new PlanOperator(0, kind, name)
            {
                Role = role,
                Properties = step.EnumerateObject().Where(static x => x.Value.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)).Select(static x => new PlanProperty(x.Name, x.Value.FormatText())).ToList(),
                Children = ReadParts(step, null).ToList()
            }
        ];
    }

    private static IEnumerable<PlanOperator> CreateSet(JsonElement set, string name, string? role) =>
        [new PlanOperator(0, PlanKind.Union, name) { Role = role, Children = set.FindAll("query_specifications").SelectMany(x => ReadParts(x, null)).ToList() }];
}
