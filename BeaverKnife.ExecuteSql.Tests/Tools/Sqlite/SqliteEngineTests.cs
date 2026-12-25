namespace BeaverKnife.ExecuteSql.Tools.Sqlite;

using SQLitePCL;

public sealed class SqliteEngineTests
{
    private static readonly string[] Words = ["CREATE", "TEMP", "TRIGGER", "END", "x", ";"];

    [Theory]
    [InlineData("CREATE TRIGGER a AFTER INSERT ON t BEGIN UPDATE t SET x = 1; DELETE FROM t; END; SELECT 1", 2)]
    [InlineData("create temporary trigger a after insert on t begin select case when 1 then 2 end; end; SELECT 1", 2)]
    [InlineData("/* a */ EXPLAIN QUERY PLAN CREATE TEMP TRIGGER a AFTER INSERT ON t BEGIN SELECT ';'; END /* b */; SELECT 1", 2)]
    [InlineData("CREATE TABLE trigger(x); CREATE VIEW v AS SELECT 1; END; SELECT 1", 4)]
    [InlineData("CREATE \"TRIGGER\" a; END; SELECT 1", 3)]
    [InlineData("TRIGGER; END; SELECT 1", 3)]
    [InlineData("CREATE TRIGGER a; SELECT 1; SELECT 2", 1)]
    public void TriggerIsOneStatement(string sql, int count)
    {
        Assert.Equal(count, new SqliteEngine().Split(sql).Count);
    }

    [Fact]
    public void StatementsAreSplitAsSqliteDoes()
    {
        Batteries.Init();
        var engine = new SqliteEngine();
        var texts = Enumerable.Range(1, 5).SelectMany(static x => CreateTexts(x)).ToList();

        Assert.Equal(9330, texts.Count);
        Assert.All(texts, x => Assert.Equal(raw.sqlite3_complete(x + ";") != 0, engine.Split(x + "; y")[^1].Text == " y"));
    }

    private static IEnumerable<string> CreateTexts(int length) =>
        length == 0 ? [string.Empty] : CreateTexts(length - 1).SelectMany(static x => Words.Select(y => $"{x} {y}"));
}
