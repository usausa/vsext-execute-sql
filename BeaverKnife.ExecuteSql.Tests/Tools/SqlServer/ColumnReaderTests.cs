namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ColumnReaderTests
{
    [Theory]
    [InlineData("CAST(255 AS tinyint)", "tinyint", "number", "255")]
    [InlineData("CAST(-32768 AS smallint)", "smallint", "number", "-32768")]
    [InlineData("CAST(-2147483648 AS int)", "int", "number", "-2147483648")]
    [InlineData("CAST(-9223372036854775808 AS bigint)", "bigint", "number", "-9223372036854775808")]
    [InlineData("CAST(1 AS bit)", "bit", "number", "1")]
    [InlineData("CAST(0 AS bit)", "bit", "number", "0")]
    [InlineData("CAST(1.10 AS decimal(10, 2))", "decimal(10,2)", "number", "1.10")]
    [InlineData("CAST(-0.5 AS numeric(38, 38))", "decimal(38,38)", "number", "-0.50000000000000000000000000000000000000")]
    [InlineData("CAST(12345678901234567890123456789012345678 AS decimal(38))", "decimal(38,0)", "number", "12345678901234567890123456789012345678")]
    [InlineData("CAST(-922337203685477.5808 AS money)", "money", "number", "-922337203685477.5808")]
    [InlineData("CAST(1.5 AS smallmoney)", "smallmoney", "number", "1.5000")]
    [InlineData("CAST(0.1 AS float)", "float", "number", "0.1")]
    [InlineData("CAST(1E300 AS float)", "float", "number", "1E+300")]
    [InlineData("CAST(0.1 AS real)", "real", "number", "0.1")]
    [InlineData("CAST('2026-12-28' AS date)", "date", "text", "2026-12-28")]
    [InlineData("CAST('2026-12-28T01:02:03.997' AS datetime)", "datetime", "text", "2026-12-28 01:02:03.997")]
    [InlineData("CAST('2026-12-28T01:02:00' AS smalldatetime)", "smalldatetime", "text", "2026-12-28 01:02:00")]
    [InlineData("CAST('0001-01-01T01:02:03.1234567' AS datetime2)", "datetime2(7)", "text", "0001-01-01 01:02:03.1234567")]
    [InlineData("CAST('2026-12-28T01:02:03' AS datetime2(0))", "datetime2(0)", "text", "2026-12-28 01:02:03")]
    [InlineData("CAST('2026-12-28T01:02:03.5-03:30' AS datetimeoffset(1))", "datetimeoffset(1)", "text", "2026-12-28 01:02:03.5 -03:30")]
    [InlineData("CAST('2026-12-28T01:02:03+09:00' AS datetimeoffset(0))", "datetimeoffset(0)", "text", "2026-12-28 01:02:03 +09:00")]
    [InlineData("CAST('23:59:59.12' AS time(2))", "time(2)", "text", "23:59:59.12")]
    [InlineData("CAST('23:59:59' AS time(0))", "time(0)", "text", "23:59:59")]
    [InlineData("CAST('6f9619ff-8b86-d011-b42d-00c04fc964ff' AS uniqueidentifier)", "uniqueidentifier", "text", "6F9619FF-8B86-D011-B42D-00C04FC964FF")]
    [InlineData("CAST('a' AS char(3))", "char(3)", "text", "a  ")]
    [InlineData("CAST('a' AS varchar(10))", "varchar(10)", "text", "a")]
    [InlineData("CAST('a' AS varchar(max))", "varchar(max)", "text", "a")]
    [InlineData("CAST(N'日本' AS nchar(2))", "nchar(2)", "text", "日本")]
    [InlineData("CAST(N'日本😀' AS nvarchar(10))", "nvarchar(10)", "text", "日本😀")]
    [InlineData("CAST(N'' AS nvarchar(max))", "nvarchar(max)", "text", "")]
    [InlineData("CAST('a' AS text)", "text", "text", "a")]
    [InlineData("CAST(N'日' AS ntext)", "ntext", "text", "日")]
    [InlineData("CAST(0x00FF AS varbinary(4))", "varbinary(4)", "text", "0x00FF")]
    [InlineData("CAST(0x AS varbinary(max))", "varbinary(max)", "text", "0x")]
    [InlineData("CAST(0x01 AS binary(2))", "binary(2)", "text", "0x0100")]
    [InlineData("CAST(0x01 AS image)", "image", "text", "0x01")]
    [InlineData("CAST('<a>1</a>' AS xml)", "xml", "text", "<a>1</a>")]
    [InlineData("hierarchyid::Parse('/1/')", "hierarchyid", "text", "0x58")]
    [InlineData("geometry::Point(1, 2, 0)", "geometry", "text", "0x00000000010C000000000000F03F0000000000000040")]
    [InlineData("CAST(1.10 AS sql_variant)", "sql_variant", "text", "1.10")]
    [InlineData("CAST(CAST(1 AS bit) AS sql_variant)", "sql_variant", "text", "1")]
    [InlineData("CAST(CAST('2026-12-28T01:02:03.997' AS datetime) AS sql_variant)", "sql_variant", "text", "2026-12-28 01:02:03.997")]
    [InlineData("CAST(CAST('2026-12-28T01:02:03.12' AS datetime2) AS sql_variant)", "sql_variant", "text", "2026-12-28 01:02:03.12")]
    [InlineData("CAST(0x01 AS sql_variant)", "sql_variant", "text", "0x01")]
    [InlineData("CAST(N'日' AS sql_variant)", "sql_variant", "text", "日")]
    [InlineData("CAST(CAST(1.5 AS money) AS sql_variant)", "sql_variant", "text", "1.5000")]
    [InlineData("CAST(NEWID() AS sql_variant)", "sql_variant", "text", null)]
    public async Task ValueIsWrittenAsText(string expression, string type, string kind, string? text)
    {
        var result = await SqlServerClient.RunAsync($"SELECT {expression} AS a, CASE WHEN 1 = 0 THEN {expression} END AS b;");

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        var columns = result.Events.OfType<ResultSetEvent>().Single().Columns;
        Assert.All(columns, x => Assert.Equal((type, kind), (x.Type, ProtocolNames.ColumnKinds.GetName(x.Kind))));
        var row = result.Events.OfType<RowsEvent>().Single().Rows[0];
        Assert.Equal((text ?? row[0], null), (row[0], row[1]));
    }

    [Fact]
    public async Task NewTypesAreWrittenAsText()
    {
        var result = await SqlServerClient.RunAsync("IF CAST(SERVERPROPERTY('ProductMajorVersion') AS int) >= 17 EXEC('SELECT CAST(''{\"a\":1}'' AS json) AS a, CAST(''[1,2.5]'' AS vector(2)) AS b') ELSE SELECT '{\"a\":1}', '[1,2.5]';");

        Assert.Equal([["{\"a\":1}", "[1,2.5]"]], result.Events.OfType<RowsEvent>().Single().Rows);
    }

    [Fact]
    public async Task ColumnsOfTableAreDescribed()
    {
        var result = await SqlServerClient.RunAsync("CREATE TABLE #t (id int NOT NULL, name nvarchar(20) NULL, version rowversion); SELECT id, name, version, id + 1, name FROM #t;");

        Assert.Equal(
            [
                new ResultColumn("id", "int", ColumnKind.Number, false),
                new ResultColumn("name", "nvarchar(20)", ColumnKind.Text, true),
                new ResultColumn("version", "timestamp", ColumnKind.Text, false),
                new ResultColumn(string.Empty, "int", ColumnKind.Number, true),
                new ResultColumn("name", "nvarchar(20)", ColumnKind.Text, true)
            ],
            result.Events.OfType<ResultSetEvent>().Single().Columns);
    }

    [Fact]
    public async Task LongValuesAreCut()
    {
        var result = await SqlServerClient.RunAsync("SELECT REPLICATE(CAST(N'あ' AS nvarchar(max)), 100000), CAST(REPLICATE(CAST('a' AS varchar(max)), 100000) AS varbinary(max)), 1;", maxCellLength: 10);

        var rows = result.Events.OfType<RowsEvent>().Single();
        Assert.Equal([["ああああああああああ", "0x61616161", "1"]], rows.Rows);
        Assert.Equal([new CutCell(0, 0, 100000), new CutCell(0, 1, 200002)], rows.Cut);
    }
}
