namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ColumnReaderTests
{
    [Theory]
    [InlineData("(-32768)::int2", "smallint", "number", "-32768")]
    [InlineData("2147483647", "integer", "number", "2147483647")]
    [InlineData("9223372036854775807", "bigint", "number", "9223372036854775807")]
    [InlineData("1.10", "numeric", "number", "1.10")]
    [InlineData("1.1::numeric(10, 2)", "numeric(10, 2)", "number", "1.10")]
    [InlineData("'NaN'::numeric", "numeric", "number", "NaN")]
    [InlineData("12345678901234567890123456789012345678901234567890.123", "numeric", "number", "12345678901234567890123456789012345678901234567890.123")]
    [InlineData("0.1::float4", "real", "number", "0.1")]
    [InlineData("0.1::float8 + 0.2::float8", "double precision", "number", "0.30000000000000004")]
    [InlineData("'-infinity'::float8", "double precision", "number", "-Infinity")]
    [InlineData("1::oid", "oid", "number", "1")]
    [InlineData("'5'::xid8", "xid8", "number", "5")]
    [InlineData("true", "boolean", "text", "t")]
    [InlineData("'a'::text", "text", "text", "a")]
    [InlineData("''::text", "text", "text", "")]
    [InlineData("'日本😀'::varchar(10)", "character varying(10)", "text", "日本😀")]
    [InlineData("'a'::char(3)", "character(3)", "text", "a  ")]
    [InlineData("'infinity'::date", "date", "text", "infinity")]
    [InlineData("'0044-03-15 BC'::date", "date", "text", "0044-03-15 BC")]
    [InlineData("'2026-12-28 01:02:03.123456'::timestamp", "timestamp without time zone", "text", "2026-12-28 01:02:03.123456")]
    [InlineData("'2026-12-28 01:02:03.5+09'::timestamptz(1)", "timestamp(1) with time zone", "text", "2026-12-27 16:02:03.5+00")]
    [InlineData("'24:00:00'::time", "time without time zone", "text", "24:00:00")]
    [InlineData("'01:02:03+09:30'::timetz", "time with time zone", "text", "01:02:03+09:30")]
    [InlineData("'1 year 2 days 3 hours'::interval", "interval", "text", "1 year 2 days 03:00:00")]
    [InlineData("'3 hours'::interval hour", "interval", "text", "03:00:00")]
    [InlineData("'\\x00ff'::bytea", "bytea", "text", "\\x00ff")]
    [InlineData("'6F9619FF-8B86-D011-B42D-00C04FC964FF'::uuid", "uuid", "text", "6f9619ff-8b86-d011-b42d-00c04fc964ff")]
    [InlineData("'{\"b\": 1.0,  \"a\": 2}'::json", "json", "text", "{\"b\": 1.0,  \"a\": 2}")]
    [InlineData("'{\"b\": 1.0,  \"a\": 2}'::jsonb", "jsonb", "text", "{\"a\": 2, \"b\": 1.0}")]
    [InlineData("B'101'::bit(3)", "bit(3)", "text", "101")]
    [InlineData("ARRAY[[1, NULL], [3, 4]]", "integer[]", "text", "{{1,NULL},{3,4}}")]
    [InlineData("ROW(1, 'a b')", "record", "text", "(1,\"a b\")")]
    [InlineData("int4range(1, 3)", "int4range", "text", "[1,3)")]
    [InlineData("'{[1,3)}'::int4multirange", "int4multirange", "text", "{[1,3)}")]
    [InlineData("point(1, 2.5)", "point", "text", "(1,2.5)")]
    [InlineData("'192.168.0.1/24'::inet", "inet", "text", "192.168.0.1/24")]
    [InlineData("'pg_am'::regclass", "regclass", "text", "pg_am")]
    [InlineData("to_tsvector('simple', 'a b')", "tsvector", "text", "'a':1 'b':2")]
    [InlineData("'<a>1</a>'::xml", "xml", "text", "<a>1</a>")]
    public async Task ValueIsWrittenAsText(string expression, string type, string kind, string text)
    {
        var result = await PostgresClient.RunAsync($"SET TIME ZONE 'UTC'; SELECT {expression} AS a, CASE WHEN false THEN {expression} END AS b;");

        Assert.Empty(result.Events.OfType<ErrorEvent>());
        var columns = Assert.Single(result.Events.OfType<ResultSetEvent>()).Columns;
        Assert.Equal(["a", "b"], columns.Select(static x => x.Name));
        Assert.All(columns, x => Assert.Equal((kind, null), (ProtocolNames.ColumnKinds.GetName(x.Kind), x.Nullable)));
        Assert.Equal(type, columns[0].Type);
        Assert.Equal([[text, null]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task ValueFollowsSettings()
    {
        var result = await PostgresClient.RunAsync("SET DateStyle = 'SQL, DMY'; SET bytea_output = 'escape'; SELECT DATE '2026-12-28', 'a'::bytea;");

        Assert.Equal([["28/12/2026", "a"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task TypeDefinedInScriptHasName()
    {
        var result = await PostgresClient.RunAsync(
            """
            BEGIN;
            CREATE SCHEMA execute_sql_test;
            SET search_path = execute_sql_test;
            CREATE TYPE mood AS ENUM ('ok');
            CREATE DOMAIN positive AS int;
            CREATE TABLE t (id int);
            INSERT INTO t VALUES (1);
            SELECT 'ok'::mood, ARRAY['ok'::mood], 1::positive, t FROM t;
            """);

        Assert.Equal(["execute_sql_test.mood", "execute_sql_test.mood[]", "integer", "unknown"], Assert.Single(result.Events.OfType<ResultSetEvent>()).Columns.Select(static x => x.Type));
        Assert.Equal([["ok", "{ok}", "1", "(1)"]], Assert.Single(result.Events.OfType<RowsEvent>()).Rows);
    }

    [Fact]
    public async Task LongValuesAreCut()
    {
        var result = await PostgresClient.RunAsync("SELECT repeat('あ', 100000), 1;", maxCellLength: 10);

        var rows = Assert.Single(result.Events.OfType<RowsEvent>());
        Assert.Equal([["ああああああああああ", "1"]], rows.Rows);
        Assert.Equal([new CutCell(0, 0, 100000)], rows.Cut);
    }
}
