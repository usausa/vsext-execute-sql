namespace BeaverKnife.ExecuteSql.Schemas;

using System.Text;
using System.Text.Json.Nodes;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools;
using BeaverKnife.ExecuteSql.Tools.Output;
using BeaverKnife.ExecuteSql.Tools.Sqlite;

public sealed class CliResultSchemaTests
{
    [Theory]
    [InlineData(0, "CREATE TABLE t (a INTEGER NOT NULL, b); INSERT INTO t VALUES (1, NULL), (2, 'x'); SELECT * FROM t; SELECT 1 AS a WHERE 0;", ":memory:")]
    [InlineData(0, "", ":memory:")]
    [InlineData(1, "SELECT 1; x; SELECT 2;", ":memory:")]
    [InlineData(2, "SELECT 1;", "/none/a.db")]
    [InlineData(2, "SELECT 1;", "${env:EXECUTE_SQL_TESTS_NONE}")]
    public async Task OutputMatchesSchema(int exitCode, string sql, string dataSource)
    {
        var client = new CliClient { Input = Encoding.UTF8.GetBytes(sql) };

        var result = await client.RunAsync(new SqliteEngine(), "run", "-", "--connection-string", $"Data Source={dataSource}", "--format", "json");

        Assert.Equal((exitCode, string.Empty), (result.ExitCode, result.Error));
        Assert.Empty(SchemaValidator.Validate(SchemaValidator.CliResult, result.Output));
    }

    [Theory]
    [InlineData("estimated")]
    [InlineData("actual")]
    public async Task PlanMatchesSchema(string plan)
    {
        var client = new CliClient { Input = "CREATE TABLE t (a, b); SELECT * FROM t JOIN t u ON t.a = u.b ORDER BY 1;"u8.ToArray() };

        var result = await client.RunAsync(new SqliteEngine(), "run", "-", "--connection-string", "Data Source=:memory:", "--format", "json", "--plan", plan, "--continue-on-error");

        Assert.Empty(SchemaValidator.Validate(SchemaValidator.CliResult, result.Output));
    }

    [Theory]
    [InlineData("results", null)]
    [InlineData("affected", null)]
    [InlineData("messages", null)]
    [InlineData("errors", null)]
    [InlineData("status", null)]
    [InlineData("elapsedMs", null)]
    [InlineData("server", "1")]
    [InlineData("status", "\"done\"")]
    [InlineData("elapsedMs", "-1")]
    [InlineData("results/0/columns", null)]
    [InlineData("results/0/rows", null)]
    [InlineData("results/0/total", "-1")]
    [InlineData("results/0/columns/0/name", null)]
    [InlineData("results/0/columns/0/type", null)]
    [InlineData("results/0/columns/0/kind", null)]
    [InlineData("results/0/columns/0/kind", "\"date\"")]
    [InlineData("results/0/columns/0/nullable", "\"false\"")]
    [InlineData("results/0/rows/0", "\"1\"")]
    [InlineData("results/0/rows/0/0", "1")]
    [InlineData("affected/0/rows", null)]
    [InlineData("affected/0/rows", "-1")]
    [InlineData("affected/0/statement", "1")]
    [InlineData("messages/0/severity", null)]
    [InlineData("messages/0/severity", "\"error\"")]
    [InlineData("messages/0/text", null)]
    [InlineData("plans", null)]
    [InlineData("plans/0/mode", "\"none\"")]
    [InlineData("plans/0/format", null)]
    [InlineData("plans/0/raw", null)]
    [InlineData("plans/0/statement", null)]
    [InlineData("plans/0/statement/text", null)]
    [InlineData("plans/0/statement/type", null)]
    [InlineData("plans/0/statement/root", null)]
    [InlineData("plans/0/statement/cost", "\"1\"")]
    [InlineData("plans/0/statement/properties/p", "1")]
    [InlineData("plans/0/statement/root/id", null)]
    [InlineData("plans/0/statement/root/kind", "\"new\"")]
    [InlineData("plans/0/statement/root/name", null)]
    [InlineData("plans/0/statement/root/selfMs", "-1")]
    [InlineData("plans/0/statement/root/object/table", "1")]
    [InlineData("plans/0/statement/root/children/0/name", null)]
    [InlineData("errors/0/code", "1")]
    [InlineData("errors/0/text", null)]
    [InlineData("errors/0/line", null)]
    [InlineData("errors/0/line", "0")]
    [InlineData("errors/0/column", null)]
    [InlineData("errors/0/column", "0")]
    public void InvalidOutputIsRejected(string location, string? value)
    {
        var output = CreateOutput();

        Assert.Empty(SchemaValidator.Validate(SchemaValidator.CliResult, output));
        Assert.NotEmpty(SchemaValidator.Validate(SchemaValidator.CliResult, Modify(output, location, value)));
    }

    [Fact]
    public void NamesFollowProtocol()
    {
        var definitions = JsonNode.Parse(SchemaValidator.Read(SchemaValidator.CliResult))!;

        Assert.Equal(ProtocolNames.ExecutionStatuses.Names, GetNames(definitions["properties"]!["status"]!));
        Assert.Equal(ProtocolNames.ColumnKinds.Names, GetNames(definitions["$defs"]!["column"]!["properties"]!["kind"]!));
        Assert.Equal(ProtocolNames.PlanModes.Names.Skip(1), GetNames(definitions["$defs"]!["plan"]!["properties"]!["mode"]!));
        Assert.Equal(ProtocolNames.PlanKinds.Names, GetNames(definitions["$defs"]!["planOperator"]!["properties"]!["kind"]!));
        Assert.Equal(ProtocolNames.MessageSeverities.Names, GetNames(definitions["$defs"]!["message"]!["properties"]!["severity"]!));
    }

    private static IEnumerable<string> GetNames(JsonNode node) => node["enum"]!.AsArray().Select(static x => (string)x!);

    private static string CreateOutput()
    {
        using var stream = new MemoryStream();
        using var output = new JsonOutput(stream);
        output.Write(new StartEvent(1, 1, "1.0.0", "SQLite"));
        output.Write(new ResultSetEvent(0, [new ResultColumn("a", "INTEGER", ColumnKind.Number, false)]));
        output.Write(new RowsEvent(0, [["1"], [null]]));
        output.Write(new ResultSetEndEvent(0, 2, 2));
        output.Write(new AffectedEvent(1, "UPDATE"));
        output.Write(new MessageEvent(MessageSeverity.Info, "a"));
        output.Write(new PlanEvent(PlanMode.Actual, "a", string.Empty, CreateStatement()));
        output.Write(new ErrorEvent("1", "a") { Line = 1, Column = 1 });
        output.Write(new EndEvent(ExecutionStatus.Error, 1.5));
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static PlanStatement CreateStatement()
    {
        var root = new PlanOperator(0, PlanKind.Sort, "a")
        {
            SelfMs = 1,
            Target = new PlanObject { Table = "t" },
            Children = [new PlanOperator(1, PlanKind.TableScan, "b")]
        };
        return new PlanStatement("a", "SELECT", root) { Cost = 1, Properties = [new PlanProperty("p", "q")] };
    }

    private static string Modify(string json, string location, string? value)
    {
        var root = JsonNode.Parse(json)!;
        var segments = location.Split('/');
        var parent = segments[..^1].Aggregate(root, static (node, x) => Int32.TryParse(x, out var index) ? node[index]! : node[x]!);
        var name = segments[^1];
        if (value is null)
        {
            Assert.True(parent.AsObject().Remove(name));
        }
        else if (parent is JsonArray array)
        {
            array[0] = JsonNode.Parse(value);
        }
        else
        {
            parent[name] = JsonNode.Parse(value);
        }

        return root.ToJsonString();
    }
}
