namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ColumnReaderTests
{
    [Theory]
    [InlineData("tinyint", "-128", "number", "-128")]
    [InlineData("tinyint(1)", "5", "number", "5")]
    [InlineData("tinyint unsigned", "255", "number", "255")]
    [InlineData("smallint", "-32768", "number", "-32768")]
    [InlineData("smallint unsigned", "65535", "number", "65535")]
    [InlineData("mediumint", "-8388608", "number", "-8388608")]
    [InlineData("mediumint unsigned", "16777215", "number", "16777215")]
    [InlineData("int", "-2147483648", "number", "-2147483648")]
    [InlineData("int unsigned", "4294967295", "number", "4294967295")]
    [InlineData("bigint", "-9223372036854775808", "number", "-9223372036854775808")]
    [InlineData("bigint unsigned", "18446744073709551615", "number", "18446744073709551615")]
    [InlineData("decimal(10,2)", "1.1", "number", "1.10")]
    [InlineData("decimal(65,30)", "-12345678901234567890123456789012345.123456789012345678901234567890", "number", "-12345678901234567890123456789012345.123456789012345678901234567890")]
    [InlineData("float", "1e7", "number", "10000000")]
    [InlineData("double", "1e-5", "number", "0.00001")]
    [InlineData("bit(1)", "b'1'", "number", "1")]
    [InlineData("bit(12)", "b'101'", "number", "5")]
    [InlineData("bit(64)", "x'FFFFFFFFFFFFFFFF'", "number", "18446744073709551615")]
    [InlineData("year", "2026", "number", "2026")]
    [InlineData("year", "0", "number", "0000")]
    [InlineData("date", "'2026-12-28'", "text", "2026-12-28")]
    [InlineData("date", "'0000-00-00'", "text", "0000-00-00")]
    [InlineData("date", "'2026-12-00'", "text", "2026-12-00")]
    [InlineData("datetime", "'2026-12-28 01:02:03'", "text", "2026-12-28 01:02:03")]
    [InlineData("datetime(6)", "'9999-12-31 23:59:59.000120'", "text", "9999-12-31 23:59:59.000120")]
    [InlineData("time(6)", "'-838:59:58.000120'", "text", "-838:59:58.000120")]
    [InlineData("timestamp(3)", "'2026-12-28 01:02:03.12'", "text", "2026-12-28 01:02:03.120")]
    [InlineData("time", "'-838:59:59'", "text", "-838:59:59")]
    [InlineData("time", "'01:02:03'", "text", "01:02:03")]
    [InlineData("time(2)", "'-00:00:00.5'", "text", "-00:00:00.50")]
    [InlineData("char(10)", "'日本😀'", "text", "日本😀")]
    [InlineData("varchar(100)", "''", "text", "")]
    [InlineData("tinytext", "'a'", "text", "a")]
    [InlineData("text", "'a\\r\\nb'", "text", "a\r\nb")]
    [InlineData("mediumtext", "'a'", "text", "a")]
    [InlineData("longtext", "'a'", "text", "a")]
    [InlineData("binary(4)", "x'0102'", "text", "0x01020000")]
    [InlineData("varbinary(100)", "x'00FF'", "text", "0x00FF")]
    [InlineData("tinyblob", "x''", "text", "0x")]
    [InlineData("blob", "'a'", "text", "0x61")]
    [InlineData("mediumblob", "'a'", "text", "0x61")]
    [InlineData("longblob", "'a'", "text", "0x61")]
    [InlineData("enum", "'b'", "text", "b", "('a', 'b')")]
    [InlineData("set", "'x,z'", "text", "x,z", "('x', 'y', 'z')")]
    [InlineData("json", "'{\"b\": 1.10, \"a\": \"日\"}'", "text", "{\"a\": \"日\", \"b\": 1.1}")]
    [InlineData("geometry", "ST_GeomFromText('POINT(1 2)')", "text", "0x000000000101000000000000000000F03F0000000000000040")]
    public async Task ValueIsWrittenAsText(string type, string value, string kind, string text, string values = "")
    {
        var result = await MySqlClient.RunInDatabaseAsync($"SET sql_mode = ''; CREATE TEMPORARY TABLE t (a {type}{values} NULL, b {type}{values} NULL); INSERT INTO t (a) VALUES ({value}); SELECT a, b FROM t;");

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        var columns = Assert.Single(result.Events.OfType<ResultSetEvent>()).Columns;
        Assert.Equal(["a", "b"], columns.Select(static x => x.Name));
        Assert.All(columns, x => Assert.Equal((type, kind, true), (x.Type, ProtocolNames.ColumnKinds.GetName(x.Kind), x.Nullable)));
        Assert.Equal([[text, null]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Theory]
    [InlineData("1", "bigint", "1", false)]
    [InlineData("NULL", "null", null, true)]
    [InlineData("'abc'", "varchar(3)", "abc", false)]
    [InlineData("0.1e0 + 0.2e0", "double", "0.30000000000000004", false)]
    [InlineData("CAST(1.5 AS DECIMAL(5,1)) / 3", "decimal(9,5)", "0.50000", true)]
    [InlineData("IF(1, CAST('2026-12-28 01:02:03.5' AS DATETIME(3)), NULL)", "datetime(3)", "2026-12-28 01:02:03.500", true)]
    [InlineData("SEC_TO_TIME(-1.5)", "time(1)", "-00:00:01.5", true)]
    [InlineData("x'0A'", "varbinary(1)", "0x0A", false)]
    [InlineData("REPEAT('a', 70000)", "mediumtext", "a", true)]
    [InlineData("@execute_sql_missing", "varbinary(65532)", null, true)]
    public async Task ExpressionIsRead(string expression, string type, string? text, bool isNullable)
    {
        var result = await MySqlClient.RunAsync($"SELECT {expression} AS a;", maxCellLength: text?.Length ?? 1);

        Assert.Equal([new ResultColumn("a", type, ProtocolNames.ColumnKinds.Find("text")!.Value, isNullable)], Assert.Single(result.Events.OfType<ResultSetEvent>()).Columns.Select(static x => x with { Kind = ColumnKind.Text }));
        Assert.Equal([[text]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task DigitsAfterPointAreFixedByColumn()
    {
        var result = await MySqlClient.RunInDatabaseAsync("CREATE TABLE t (a float(10,2), b double(30,3), c decimal(8,2) ZEROFILL); INSERT INTO t VALUES (1.1, 1e20, 1.5); SELECT * FROM t;");

        Assert.Equal(["float", "double", "decimal(8,2)"], Assert.Single(result.Events.OfType<ResultSetEvent>()).Columns.Select(static x => x.Type));
        Assert.Equal([["1.10", "100000000000000000000.000", "000001.50"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task LongValuesAreCut()
    {
        var result = await MySqlClient.RunAsync("SELECT REPEAT('あ', 100000), CAST(REPEAT('a', 100000) AS BINARY), 1;", maxCellLength: 10);

        var rows = Assert.Single(result.Events.OfType<RowsEvent>());
        Assert.Equal([["ああああああああああ", "0x61616161", "1"]], rows.Rows);
        Assert.Equal([new CutCell(0, 0, 100000), new CutCell(0, 1, 200002)], rows.Cut);
    }
}
