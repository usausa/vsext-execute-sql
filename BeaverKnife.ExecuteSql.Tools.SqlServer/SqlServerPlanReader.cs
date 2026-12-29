namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Globalization;
using System.Xml.Linq;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;

internal sealed class SqlServerPlanReader
{
    public const string ColumnName = "Microsoft SQL Server 2005 XML Showplan";

    private const string Format = "sqlserver-xml";

    private static readonly string[] StatementProperties = ["StatementOptmEarlyAbortReason"];

    private static readonly string[] PlanProperties = ["DegreeOfParallelism", "NonParallelPlanReason", "MemoryGrant"];

    private readonly string text;

    private readonly XElement root;

    public SqlServerPlanReader(string text)
    {
        this.text = text;
        root = XElement.Parse(text);
    }

    public string? FindDatabase() =>
        root.Descendants().LastOrDefault(static x => x.Is("StmtUseDb"))?.FindName("Database");

    public IEnumerable<PlanEvent> Read(PlanMode mode)
    {
        var plans = root.Descendants()
            .Where(static x => x.Is("StmtSimple", "StmtCond", "StmtCursor", "StmtReceive"))
            .SelectMany(static x => FindPlans(x).Select(plan => (Statement: x, Plan: plan, Root: plan.Find("RelOp"))))
            .Where(static x => x.Root is not null)
            .ToList();
        foreach (var (statement, plan, planRoot) in plans)
        {
            yield return new PlanEvent(mode, Format, plans.Count == 1 ? text : CreateText(statement), CreateStatement(statement, plan, planRoot!));
        }
    }

    private static IEnumerable<XElement> FindPlans(XElement statement) => statement.Elements()
        .Where(static x => x.Is("Condition", "CursorPlan", "ReceivePlan"))
        .Prepend(statement)
        .SelectMany(static x => x.FindAll("Operation").Prepend(x))
        .SelectMany(static x => x.FindAll("QueryPlan"));

    private string CreateText(XElement statement)
    {
        var result = statement;
        foreach (var parent in root.Descendants().First(static x => x.Is("Statements")).AncestorsAndSelf())
        {
            result = new XElement(parent.Name, parent.Attributes(), result);
        }

        return result.ToString(SaveOptions.DisableFormatting);
    }

    private static PlanStatement CreateStatement(XElement statement, XElement plan, XElement planRoot)
    {
        var value = SqlServerPlanOperator.Create(planRoot, statement.IsTrue("ExclusiveProfileTimeActive"));
        var time = plan.Find("QueryTimeStats");
        return new PlanStatement(TrimText(statement.FindText("StatementText") ?? string.Empty), statement.FindText("StatementType") ?? string.Empty, value)
        {
            Cost = statement.FindNumber("StatementSubTreeCost") ?? value.Cost,
            ElapsedMs = time?.FindNumber("ElapsedTime"),
            CpuMs = time?.FindNumber("CpuTime"),
            PlanningMs = plan.FindNumber("CompileTime"),
            Properties = [.. CreateProperties(statement, StatementProperties), .. CreateProperties(plan, PlanProperties), .. (plan.Find("ParameterList")?.FindAll("ColumnReference") ?? []).SelectMany(CreateParameter)],
            Warnings = SqlServerPlanText.FormatWarnings(plan.Find("Warnings")),
            Suggestions = plan.Descendants().Where(static x => x.Is("MissingIndexGroup")).SelectMany(CreateSuggestions).ToList()
        };
    }

    private static string TrimText(string text)
    {
        var tokens = SqlScanner.Scan(text, SqlSyntax.SqlServer).Where(static x => x.Kind != SqlTokenKind.Semicolon).ToList();
        return tokens.Count == 0 ? text.Trim() : text[tokens[0].Start..tokens[^1].End];
    }

    private static IEnumerable<PlanProperty> CreateProperties(XElement element, IEnumerable<string> names)
    {
        foreach (var name in names)
        {
            if (element.FindText(name) is { } value)
            {
                yield return new PlanProperty(name, value);
            }
        }
    }

    private static IEnumerable<PlanProperty> CreateParameter(XElement parameter)
    {
        var compiled = parameter.FindText("ParameterCompiledValue");
        var value = parameter.FindText("ParameterRuntimeValue") ?? compiled;
        if (value is not null)
        {
            yield return new PlanProperty(parameter.FindName("Column") ?? string.Empty, (compiled is null) || (compiled == value) ? value : $"{value} (compiled for {compiled})");
        }
    }

    private static IEnumerable<string> CreateSuggestions(XElement group)
    {
        var impact = Math.Round(group.FindNumber("Impact") ?? 0).ToString(CultureInfo.InvariantCulture);
        foreach (var index in group.FindAll("MissingIndex"))
        {
            var keys = String.Join(", ", GetColumns(index, "EQUALITY").Concat(GetColumns(index, "INEQUALITY")));
            var included = String.Join(", ", GetColumns(index, "INCLUDE"));
            yield return $"Add an index to '{index.FindName("Schema")}.{index.FindName("Table")}' ({keys}){(included.Length == 0 ? string.Empty : $" INCLUDE ({included})")}. It can reduce the cost by {impact}%.";
        }
    }

    private static IEnumerable<string?> GetColumns(XElement index, string usage) => index.FindAll("ColumnGroup")
        .Where(x => x.FindText("Usage") == usage)
        .SelectMany(static x => x.FindAll("Column"))
        .Select(static x => x.FindName("Name"));
}
