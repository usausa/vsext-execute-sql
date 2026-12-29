namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Plans;
using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class SqlServerPlanReaderTests
{
    private const string Scan = """<RelOp PhysicalOp="Table Scan" LogicalOp="Table Scan" />""";

    [Fact]
    public void StatementIsRead()
    {
        var xml = CreateDocument(
            """
            <StmtSimple StatementText="&#xa;-- a&#xa;; SELECT 1 ; " StatementType="SELECT" StatementSubTreeCost="0.5" StatementOptmEarlyAbortReason="TimeOut">
            <QueryPlan DegreeOfParallelism="4" MemoryGrant="1024" CompileTime="3">
            <MissingIndexes>
            <MissingIndexGroup Impact="99.6"><MissingIndex Database="[d]" Schema="[dbo]" Table="[t]"><ColumnGroup Usage="INCLUDE"><Column Name="[x]" /><Column Name="[y]" /></ColumnGroup><ColumnGroup Usage="INEQUALITY"><Column Name="[c]" /></ColumnGroup><ColumnGroup Usage="EQUALITY"><Column Name="[a]" /><Column Name="[b]" /></ColumnGroup></MissingIndex></MissingIndexGroup>
            <MissingIndexGroup Impact="10"><MissingIndex Schema="[dbo]" Table="[u]"><ColumnGroup Usage="EQUALITY"><Column Name="[a]" /></ColumnGroup></MissingIndex></MissingIndexGroup>
            </MissingIndexes>
            <Warnings NoJoinPredicate="1" UnmatchedIndexes="true" SpatialGuess="0"><PlanAffectingConvert ConvertIssue="Seek Plan" Expression="CONVERT_IMPLICIT(int,[d].[dbo].[t].[a],0)" /></Warnings>
            <QueryTimeStats ElapsedTime="12" CpuTime="10" />
            <RelOp NodeId="0" PhysicalOp="Table Scan" LogicalOp="Table Scan" />
            <ParameterList><ColumnReference Column="@a" ParameterCompiledValue="(1)" ParameterRuntimeValue="(2)" /><ColumnReference Column="@b" ParameterCompiledValue="(1)" ParameterRuntimeValue="(1)" /><ColumnReference Column="@c" ParameterCompiledValue="(3)" /><ColumnReference Column="@d" /><ColumnReference Column="@e" ParameterRuntimeValue="(4)" /></ParameterList>
            </QueryPlan>
            </StmtSimple>
            """);

        var plan = Assert.Single(Read(xml));

        Assert.Equal((PlanMode.Actual, "sqlserver-xml", xml), (plan.Mode, plan.Format, plan.Raw));
        var statement = plan.Statement;
        Assert.Equal(("SELECT 1", "SELECT", 0.5, 12, 10, 3), (statement.Text, statement.Type, statement.Cost, statement.ElapsedMs, statement.CpuMs, statement.PlanningMs));
        Assert.Equal(
            [new PlanProperty("StatementOptmEarlyAbortReason", "TimeOut"), new PlanProperty("DegreeOfParallelism", "4"), new PlanProperty("MemoryGrant", "1024"), new PlanProperty("@a", "(2) (compiled for (1))"), new PlanProperty("@b", "(1)"), new PlanProperty("@c", "(3)"), new PlanProperty("@e", "(4)")],
            statement.Properties);
        Assert.Equal(["NoJoinPredicate", "UnmatchedIndexes", "PlanAffectingConvert: ConvertIssue=Seek Plan, Expression=CONVERT_IMPLICIT(int,t.a,0)"], statement.Warnings);
        Assert.Equal(["Add an index to 'dbo.t' (a, b, c) INCLUDE (x, y). It can reduce the cost by 100%.", "Add an index to 'dbo.u' (a). It can reduce the cost by 10%."], statement.Suggestions.Select(static x => x.Text));
        Assert.Equal(["CREATE INDEX [IX_t_a_b_c] ON [dbo].[t] ([a], [b], [c]) INCLUDE ([x], [y]);", "CREATE INDEX [IX_u_a] ON [dbo].[u] ([a]);"], statement.Suggestions.Select(static x => x.Sql));
    }

    [Theory]
    [InlineData("[D]", "[t 1]", "[a]]b]", "dbo.t 1", "CREATE INDEX [IX_t 1_a]]b] ON [dbo].[t 1] ([a]]b]);")]
    [InlineData("[o]]1]", "[t]", "[a]", "dbo.t", "CREATE INDEX [IX_t_a] ON [o]]1].[dbo].[t] ([a]);")]
    [InlineData("[tempdb]", "[##t]", "[a]", "dbo.##t", "CREATE INDEX [IX_##t_a] ON [dbo].[##t] ([a]);")]
    public void NamesOfSuggestedIndexAreQuoted(string database, string table, string column, string expectedTable, string expectedSql)
    {
        var suggestion = ReadSuggestion(database, table, column);

        Assert.StartsWith($"Add an index to '{expectedTable}' (", suggestion.Text, StringComparison.Ordinal);
        Assert.Equal(expectedSql, suggestion.Sql);
    }

    [Fact]
    public void SuffixOfTemporaryTableIsRemoved()
    {
        var suggestion = ReadSuggestion("[tempdb]", $"[{"#a_b".PadRight(116, '_')}00000000000C]", "[c]");

        Assert.StartsWith("Add an index to 'dbo.#a_b' (c).", suggestion.Text, StringComparison.Ordinal);
        Assert.Equal("CREATE INDEX [IX_#a_b_c] ON [dbo].[#a_b] ([c]);", suggestion.Sql);
    }

    [Fact]
    public void NameOfSuggestedIndexIsLimited()
    {
        var table = new string('t', 120);
        var name = $"IX_{table}_column"[..128];

        Assert.Equal($"CREATE INDEX [{name}] ON [dbo].[{table}] ([column]);", ReadSuggestion("[d]", $"[{table}]", "[column]").Sql);
    }

    [Fact]
    public void StatementsAreSeparated()
    {
        var xml = CreateDocument(
            $"""
            <StmtSimple StatementText="PRINT 1" StatementType="PRINT" />
            <StmtCond StatementText="IF" StatementType="COND WITH QUERY"><Condition><QueryPlan>{Scan}</QueryPlan></Condition><Then><Statements><StmtSimple StatementText="A" StatementType="SELECT"><QueryPlan>{Scan}</QueryPlan></StmtSimple></Statements></Then></StmtCond>
            <StmtSimple StatementText="EXEC p" StatementType="EXECUTE PROC"><StoredProc><Statements><StmtSimple StatementText="B" StatementType="UPDATE"><QueryPlan>{Scan}</QueryPlan></StmtSimple></Statements></StoredProc></StmtSimple>
            <StmtCursor StatementText="C" StatementType="DECLARE CURSOR"><CursorPlan><Operation OperationType="PopulateQuery"><QueryPlan><RelOp PhysicalOp="Sort" LogicalOp="Sort" EstimatedTotalSubtreeCost="2" /></QueryPlan></Operation><Operation OperationType="FetchQuery"><QueryPlan>{Scan}</QueryPlan></Operation></CursorPlan></StmtCursor>
            <StmtReceive StatementText="D" StatementType="RECEIVE"><ReceivePlan><Operation><QueryPlan>{Scan}</QueryPlan></Operation></ReceivePlan></StmtReceive>
            """);

        var plans = Read(xml);

        Assert.Equal(["IF", "A", "B", "C", "C", "D"], plans.Select(static x => x.Statement.Text));
        Assert.Equal(2, plans[3].Statement.Cost);
        Assert.StartsWith("<ShowPlanXML xmlns=\"http://schemas.microsoft.com/sqlserver/2004/07/showplan\" Version=\"1.5\"><BatchSequence><Batch><Statements><StmtSimple StatementText=\"B\"", plans[2].Raw, StringComparison.Ordinal);
        Assert.Equal(["IF", "A"], Read(plans[0].Raw).Select(static x => x.Statement.Text));
        Assert.Equal(["B"], Read(plans[2].Raw).Select(static x => x.Statement.Text));
    }

    [Theory]
    [InlineData("""<StmtUseDb Database="[a]" /><StmtUseDb Database="[b]]c]" />""", "b]c")]
    [InlineData("""<StmtUseDb Database="a" />""", "a")]
    [InlineData("""<StmtSimple StatementText="USE a" />""", null)]
    public void LastDatabaseIsFound(string statements, string? expected)
    {
        Assert.Equal(expected, new SqlServerPlanReader(CreateDocument(statements), "d").FindDatabase());
    }

    [Fact]
    public void OperatorIsRead()
    {
        var root = ReadRoot(
            """
            <RelOp NodeId="1" PhysicalOp="Nested Loops" LogicalOp="Inner Join" EstimateRows="10" EstimateRebinds="0" EstimateRewinds="0" EstimatedTotalSubtreeCost="1.5">
            <Warnings><ColumnsWithNoStatistics><ColumnReference Table="[t]" Column="a" /></ColumnsWithNoStatistics><SpillToTempDb SpillLevel="1" SpilledThreadCount="2" /></Warnings>
            <RunTimeInformation><RunTimeCountersPerThread Thread="0" ActualRows="40" ActualExecutions="1" ActualElapsedms="30" ActualCPUms="20" /></RunTimeInformation>
            <NestedLoops>
            <RelOp NodeId="2" PhysicalOp="Index Seek" LogicalOp="Index Seek" EstimateRows="2" EstimateRebinds="3" EstimateRewinds="1" EstimatedTotalSubtreeCost="1">
            <RunTimeInformation><RunTimeCountersPerThread Thread="0" ActualRows="7" ActualRowsRead="9" ActualExecutions="5" ActualElapsedms="21" ActualCPUms="3" ActualLogicalReads="11" ActualPhysicalReads="0" /></RunTimeInformation>
            <IndexScan><Object Database="[d]" Schema="[dbo]" Table="[t]" Index="[i x]" Alias="[y]" /></IndexScan>
            </RelOp>
            <RelOp NodeId="3" PhysicalOp="Table Scan" LogicalOp="Table Scan" EstimatedTotalSubtreeCost="1"><TableScan><Object Table="[u]" /></TableScan></RelOp>
            </NestedLoops>
            </RelOp>
            """);

        Assert.Equal((1, PlanKind.Join, "Nested Loops", "Inner Join", null), (root.Id, root.Kind, root.Name, root.Detail, root.Target));
        Assert.Equal((10, 40, 1), (root.EstimatedRows, root.ActualRows, root.Loops));
        Assert.Equal((1.5, 0, 30, 9, 20), (root.Cost, root.SelfCost, root.ElapsedMs, root.SelfMs, root.CpuMs));
        Assert.Equal((null, null, null), (root.LogicalReads, root.PhysicalReads, root.Workers));
        Assert.Equal(["ColumnsWithNoStatistics: t.a", "SpillToTempDb: SpillLevel=1, SpilledThreadCount=2"], root.Warnings);
        var seek = root.Children[0];
        Assert.Equal((2, PlanKind.IndexSeek, null), (seek.Id, seek.Kind, seek.Detail));
        Assert.Equal(new PlanObject { Schema = "dbo", Table = "t", Index = "i x", Alias = "y" }, seek.Target);
        Assert.Equal((10, 7, 5, 11, 0, 21), (seek.EstimatedRows, seek.ActualRows, seek.Loops, seek.LogicalReads, seek.PhysicalReads, seek.SelfMs));
        Assert.Contains(new PlanProperty("EstimateRebinds", "3"), seek.Properties);
        Assert.Equal(new PlanProperty("ActualRowsRead", "9"), seek.Properties[^1]);
        var scan = root.Children[1];
        Assert.Equal((null, null, null, null, null), (scan.EstimatedRows, scan.ActualRows, scan.Loops, scan.ElapsedMs, scan.SelfMs));
        Assert.Empty(scan.Children);
    }

    [Theory]
    [InlineData("Hash Match", "Inner Join", "", PlanKind.Join, "Hash Match")]
    [InlineData("Hash Match", "Aggregate", "", PlanKind.Aggregate, "Hash Match")]
    [InlineData("Hash Match", "Flow Distinct", "", PlanKind.Aggregate, "Hash Match")]
    [InlineData("Hash Match", "Union", "", PlanKind.Union, "Hash Match")]
    [InlineData("Clustered Index Seek", "Clustered Index Seek", "<IndexScan Lookup=\"1\" />", PlanKind.Lookup, "Key Lookup")]
    [InlineData("Clustered Index Seek", "Clustered Index Seek", "<IndexScan Lookup=\"true\" />", PlanKind.Lookup, "Key Lookup")]
    [InlineData("Clustered Index Seek", "Clustered Index Seek", "<IndexScan Lookup=\"0\" />", PlanKind.IndexSeek, "Clustered Index Seek")]
    [InlineData("RID Lookup", "RID Lookup", "", PlanKind.Lookup, "RID Lookup")]
    [InlineData("Clustered Index Scan", "Clustered Index Scan", "", PlanKind.TableScan, "Clustered Index Scan")]
    [InlineData("Index Scan", "Index Scan", "", PlanKind.IndexScan, "Index Scan")]
    [InlineData("Row Count Spool", "Lazy Spool", "", PlanKind.Materialize, "Row Count Spool")]
    [InlineData("Clustered Index Merge", "Merge", "", PlanKind.Modify, "Clustered Index Merge")]
    [InlineData("Merge Join", "Inner Join", "", PlanKind.Join, "Merge Join")]
    [InlineData("Compute Scalar", "Compute Scalar", "", PlanKind.Compute, "Compute Scalar")]
    [InlineData("Top", "Top", "", PlanKind.Limit, "Top")]
    [InlineData("Sort", "TopN Sort", "", PlanKind.Sort, "Sort")]
    [InlineData("Filter", "Filter", "", PlanKind.Filter, "Filter")]
    [InlineData("Concatenation", "Concatenation", "", PlanKind.Union, "Concatenation")]
    [InlineData("Constant Scan", "Constant Scan", "", PlanKind.Constant, "Constant Scan")]
    [InlineData("Table-valued function", "Table-valued function", "", PlanKind.Function, "Table-valued function")]
    [InlineData("Parallelism", "Gather Streams", "", PlanKind.Exchange, "Parallelism")]
    [InlineData("Quantum Scan", "Quantum Scan", "", PlanKind.Other, "Quantum Scan")]
    public void KindIsFound(string physical, string logical, string content, PlanKind kind, string name)
    {
        var root = ReadRoot($"""<RelOp PhysicalOp="{physical}" LogicalOp="{logical}">{content}</RelOp>""");

        Assert.Equal((kind, name), (root.Kind, root.Name));
    }

    [Fact]
    public void TimeOfParallelOperatorIsLongestThread()
    {
        var root = ReadRoot(CreateOperator(
            "Parallelism",
            [(0, 100, 1, "Row")],
            CreateOperator("Hash Match", [(0, 0, 0, "Row"), (1, 90, 1, "Row"), (2, 60, 1, "Row")], CreateOperator("Table Scan", [(0, 0, 0, "Row"), (1, 80, 1, "Row"), (2, 20, 1, "Row")]))));

        var values = root.Enumerate().ToList();
        Assert.Equal([100, 90, 80], values.Select(static x => x.ElapsedMs));
        Assert.Equal([10, 40, 80], values.Select(static x => x.SelfMs));
        Assert.Equal([null, 2, 2], values.Select(static x => x.Workers));
        Assert.Equal([1, 2, 2], values.Select(static x => x.Loops));
    }

    [Theory]
    [InlineData(1, 50)]
    [InlineData(0, 20)]
    public void CoordinatorIsUsedWhenItIsExecuted(int executions, double expected)
    {
        var root = ReadRoot(CreateOperator("Hash Match", [(0, 50, executions, "Row"), (1, 20, 1, "Row")]));

        Assert.Equal((expected, expected, 1), (root.ElapsedMs, root.SelfMs, root.Workers));
    }

    [Fact]
    public void OperatorWithoutExecutionHasNoTime()
    {
        var root = ReadRoot(CreateOperator("Table Scan", [(0, 0, 0, "Row")]));

        Assert.Equal((0, 0, 0), (root.Loops, root.ElapsedMs, root.SelfMs));
    }

    [Fact]
    public void TimeOfBatchModeDoesNotContainChildren()
    {
        var root = ReadRoot(CreateOperator("Sort", [(0, 100, 1, "Row")], CreateOperator("Hash Match", [(0, 30, 1, "Batch")], CreateOperator("Columnstore Index Scan", [(0, 40, 1, "Batch")]))));

        Assert.Equal([30, 30, 40], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Fact]
    public void TimeOfOperatorWithoutTimeIsKeptForParent()
    {
        var root = ReadRoot(CreateOperator("Sort", [(0, 100, 1, "Row")], $"""<RelOp PhysicalOp="Compute Scalar" LogicalOp="Compute Scalar">{CreateOperator("Table Scan", [(0, 70, 1, "Row")])}</RelOp>"""));

        Assert.Equal([30, null, 70], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Fact]
    public void TimeShorterThanChildIsZero()
    {
        var root = ReadRoot(CreateOperator("Sort", [(0, 5, 1, "Row")], CreateOperator("Table Scan", [(0, 9, 1, "Row")])));

        Assert.Equal([0, 9], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Fact]
    public void ExclusiveTimeIsNotReduced()
    {
        var root = Assert.Single(Read(CreateDocument($"""<StmtSimple ExclusiveProfileTimeActive="1"><QueryPlan>{CreateOperator("Sort", [(0, 5, 1, "Row")], CreateOperator("Table Scan", [(0, 9, 1, "Row")]))}</QueryPlan></StmtSimple>"""))).Statement.Root;

        Assert.Equal([5, 9], root.Enumerate().Select(static x => x.SelfMs));
    }

    [Theory]
    [InlineData("[d].[dbo].[t].[a] as [x].[a]=(1)", "x.a=(1)")]
    [InlineData("[d].[dbo].[t].[a]=[@1] AND [Expr1001] like N'[a].[b] as [c]''[d]'", "t.a=@1 AND Expr1001 like N'[a].[b] as [c]''[d]'")]
    [InlineData("[d].[dbo].[my t].[a]]b]=[t].[日本]", "[my t].[a]]b]=t.日本")]
    [InlineData("[a]]b].[c]=[d]", "[a]]b].c=d")]
    [InlineData("#t.[a] as [x].[a]=@t.[b]", "x.a=@t.b")]
    [InlineData("CAST([d].[dbo].[t].[a] as int)", "CAST(t.a as int)")]
    [InlineData("'a[b", "'a[b")]
    public void NamesInExpressionAreShortened(string expression, string expected)
    {
        Assert.Equal(expected, ReadCondition($"<Filter>{CreateScalar("Predicate", expression)}</Filter>"));
    }

    [Theory]
    [InlineData("<Filter />", null)]
    [InlineData("<IndexScan><SeekPredicates><SeekPredicateNew><SeekKeys>{EQ a (1)}{GE b (2)}{LT b (3)}</SeekKeys></SeekPredicateNew></SeekPredicates></IndexScan>", "a=(1) AND b>=(2) AND b<(3)")]
    [InlineData("<IndexScan><SeekPredicates><SeekPredicateNew>{EQ a (1)}</SeekPredicateNew><SeekPredicateNew>{EQ a (2)}</SeekPredicateNew></SeekPredicates>{Predicate c}</IndexScan>", "(a=(1) OR a=(2)) AND c")]
    [InlineData("<IndexScan><SeekPredicates><SeekPredicateNew>{EQ a (1)}</SeekPredicateNew></SeekPredicates>{Predicate b OR c}</IndexScan>", "a=(1) AND (b OR c)")]
    [InlineData("<IndexScan>{Predicate b OR c}</IndexScan>", "b OR c")]
    [InlineData("<IndexScan><SeekPredicates><SeekPredicateNew>{GT a (1)}{LE a (2)}{IS b NULL}</SeekPredicateNew></SeekPredicates></IndexScan>", "a>(1) AND a<=(2) AND b IS NULL")]
    [InlineData("<Hash><HashKeysBuild>{t a}{t b}</HashKeysBuild><HashKeysProbe>{u a}{u b}</HashKeysProbe>{ProbeResidual t.a=u.a AND t.b=u.b}</Hash>", "u.a=t.a AND u.b=t.b")]
    [InlineData("<Hash><HashKeysBuild>{t a}</HashKeysBuild><HashKeysProbe>{u a}</HashKeysProbe>{ProbeResidual x}</Hash>", "u.a=t.a AND x")]
    [InlineData("<Hash>{Predicate x}{ProbeResidual x}</Hash>", "x")]
    [InlineData("<Merge>{Residual x}</Merge>", "x")]
    [InlineData("<Hash><HashKeysBuild>{t a}{t b}</HashKeysBuild></Hash>", "t.a, t.b")]
    [InlineData("<Merge><InnerSideJoinColumns>{t a}</InnerSideJoinColumns><OuterSideJoinColumns>{u a}</OuterSideJoinColumns></Merge>", "u.a=t.a")]
    [InlineData("<Parallelism><PartitionColumns>{t a}</PartitionColumns><OrderBy>{ASC t b}{DESC t c}</OrderBy></Parallelism>", "t.a; t.b, t.c DESC")]
    [InlineData("<Parallelism><PartitionColumns>{t a}</PartitionColumns><OrderBy>{ASC t a}</OrderBy></Parallelism>", "t.a")]
    [InlineData("<Top>{TopExpression (3)}</Top>", "(3)")]
    [InlineData("<StreamAggregate><GroupBy>{t a}</GroupBy></StreamAggregate>", "t.a")]
    [InlineData("<Filter>{Predicate a}<RelOp PhysicalOp='Filter' LogicalOp='Filter'><Filter>{Predicate b}</Filter></RelOp></Filter>", "a")]
    public void ConditionIsRead(string content, string? expected)
    {
        Assert.Equal(expected, ReadCondition(Expand(content)));
    }

    private static string Expand(string content)
    {
        var parts = content.Split('{', '}');
        return String.Concat(parts.Select(static (x, i) => i % 2 == 0 ? x : ExpandItem(x.Split(' ', 2))));
    }

    private static string ExpandItem(string[] item) => item[0] switch
    {
        "EQ" or "IS" => CreateRange("Prefix", item[0], item[1].Split(' ')),
        "GE" or "GT" => CreateRange("StartRange", item[0], item[1].Split(' ')),
        "LT" or "LE" => CreateRange("EndRange", item[0], item[1].Split(' ')),
        "ASC" or "DESC" => $"""<OrderByColumn Ascending="{(item[0] == "ASC" ? "1" : "0")}">{CreateColumn(item[1].Split(' '))}</OrderByColumn>""",
        "Predicate" or "ProbeResidual" or "Residual" or "TopExpression" => CreateScalar(item[0], item[1]),
        _ => CreateColumn(item)
    };

    private static string CreateColumn(string[] names) => $"""<ColumnReference Table="[{names[0]}]" Column="{names[1]}" />""";

    private static string CreateRange(string name, string type, string[] values) =>
        $"""<{name} ScanType="{type}"><RangeColumns><ColumnReference Table="[t]" Column="{values[0]}" /></RangeColumns><RangeExpressions><ScalarOperator ScalarString="{values[1]}" /></RangeExpressions></{name}>""";

    private static string CreateScalar(string name, string expression) =>
        $"""<{name}><ScalarOperator ScalarString="{expression}"><Compare><ScalarOperator ScalarString="z" /></Compare></ScalarOperator></{name}>""";

    private static string CreateOperator(string name, IEnumerable<(int Thread, int Elapsed, int Executions, string Mode)> threads, string content = "")
    {
        var counters = threads.Select(static x => $"""<RunTimeCountersPerThread Thread="{x.Thread}" ActualRows="1" ActualElapsedms="{x.Elapsed}" ActualExecutions="{x.Executions}" ActualExecutionMode="{x.Mode}" />""");
        return $"""<RelOp PhysicalOp="{name}" LogicalOp="{name}"><RunTimeInformation>{String.Concat(counters)}</RunTimeInformation><Content>{content}</Content></RelOp>""";
    }

    private static string? ReadCondition(string content) => ReadRoot($"""<RelOp PhysicalOp="a" LogicalOp="a">{content}</RelOp>""").Condition;

    private static PlanOperator ReadRoot(string root) => Assert.Single(Read(CreateDocument($"<StmtSimple><QueryPlan>{root}</QueryPlan></StmtSimple>"))).Statement.Root;

    private static PlanSuggestion ReadSuggestion(string database, string table, string column)
    {
        var index = $"""<MissingIndex Database="{database}" Schema="[dbo]" Table="{table}"><ColumnGroup Usage="EQUALITY"><Column Name="{column}" /></ColumnGroup></MissingIndex>""";
        var plan = Assert.Single(Read(CreateDocument($"""<StmtSimple><QueryPlan><MissingIndexes><MissingIndexGroup Impact="10">{index}</MissingIndexGroup></MissingIndexes>{Scan}</QueryPlan></StmtSimple>""")));
        return Assert.Single(plan.Statement.Suggestions);
    }

    private static List<PlanEvent> Read(string xml) => new SqlServerPlanReader(xml, "d").Read(PlanMode.Actual).ToList();

    private static string CreateDocument(string statements) =>
        $"""<ShowPlanXML xmlns="http://schemas.microsoft.com/sqlserver/2004/07/showplan" Version="1.5"><BatchSequence><Batch><Statements>{statements}</Statements></Batch></BatchSequence></ShowPlanXML>""";
}
