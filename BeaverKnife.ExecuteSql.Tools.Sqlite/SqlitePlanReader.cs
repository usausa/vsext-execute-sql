namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.Sqlite;

using SQLitePCL;

internal sealed class SqlitePlanReader
{
    public const string Prefix = "EXPLAIN QUERY PLAN ";

    private const string Format = "sqlite-text";

    private static readonly (string Name, int Counter)[] Counters =
    [
        ("Fullscan steps", raw.SQLITE_STMTSTATUS_FULLSCAN_STEP),
        ("Sort operations", raw.SQLITE_STMTSTATUS_SORT),
        ("Autoindex inserts", raw.SQLITE_STMTSTATUS_AUTOINDEX),
        ("Virtual machine steps", raw.SQLITE_STMTSTATUS_VM_STEP)
    ];

    private readonly List<(int Id, int ParentId, string Text)> lines = [];

    private readonly ExecutionUnit unit;

    private IReadOnlyList<PlanProperty> properties = [];

    private double? elapsedMs;

    public SqlitePlanReader(ExecutionUnit unit)
    {
        this.unit = unit;
    }

    public static bool CanRead(ExecutionUnit unit, PlanMode mode) => (mode != PlanMode.None) && (unit.Keyword is not ("PRAGMA" or "EXPLAIN"));

    public async Task ReadAsync(SqliteDataReader reader)
    {
        while (await reader.ReadAsync(CancellationToken.None).ConfigureAwait(false))
        {
            lines.Add((reader.GetInt32(0), reader.GetInt32(1), reader.GetString(3)));
        }
    }

    public void ReadCounters(sqlite3 database)
    {
        var handle = database.DangerousGetHandle();
        var statement = NativeMethods.GetNextStatement(handle, IntPtr.Zero);
        while ((statement != IntPtr.Zero) && (Marshal.PtrToStringUTF8(NativeMethods.GetSql(statement)) != unit.Text))
        {
            statement = NativeMethods.GetNextStatement(handle, statement);
        }

        if (statement != IntPtr.Zero)
        {
            properties = Counters.Select(x => new PlanProperty(x.Name, NativeMethods.GetStatus(statement, x.Counter, 0).ToString(CultureInfo.InvariantCulture))).ToList();
        }
    }

    public void SetElapsed(TimeSpan elapsed)
    {
        elapsedMs = Math.Round(elapsed.TotalMilliseconds, 3);
    }

    public PlanEvent? Create(PlanMode mode)
    {
        if ((lines.Count == 0) && !SqliteChangeFinder.IsRowChange(unit))
        {
            return null;
        }

        var children = lines.ToLookup(static x => x.ParentId);
        var root = new PlanOperator(0, GetRootKind(children[0].Select(static x => x.Text)), unit.Keyword) { Children = CreateOperators(children, 0) };
        var statement = new PlanStatement(unit.Source[unit.CodeStart..unit.End].TrimEnd(';').TrimEnd(), unit.Keyword, root)
        {
            ElapsedMs = elapsedMs,
            Properties = properties,
            Suggestions = SqlitePlanOperator.FindMissingIndexes(root)
        };
        return new PlanEvent(mode, Format, CreateText(children), statement);
    }

    private PlanKind GetRootKind(IEnumerable<string> texts)
    {
        if (unit.Keyword is not ("SELECT" or "VALUES"))
        {
            return PlanKind.Modify;
        }

        return texts.Count(SqlitePlanOperator.IsTable) > 1 ? PlanKind.Join : PlanKind.Compute;
    }

    private static List<PlanOperator> CreateOperators(ILookup<int, (int Id, int ParentId, string Text)> children, int parentId) =>
        children[parentId].Select(x => SqlitePlanOperator.Create(x.Id, x.Text) with { Children = CreateOperators(children, x.Id) }).ToList();

    private static string CreateText(ILookup<int, (int Id, int ParentId, string Text)> children)
    {
        var text = new StringBuilder("QUERY PLAN\n");
        AppendLines(text, children, 0, string.Empty);
        return text.ToString();
    }

    private static void AppendLines(StringBuilder text, ILookup<int, (int Id, int ParentId, string Text)> children, int parentId, string indent)
    {
        var values = children[parentId].ToList();
        for (var i = 0; i < values.Count; i++)
        {
            var isLast = i == values.Count - 1;
            text.Append(indent).Append(isLast ? "`--" : "|--").Append(values[i].Text).Append('\n');
            AppendLines(text, children, values[i].Id, indent + (isLast ? "   " : "|  "));
        }
    }
}
