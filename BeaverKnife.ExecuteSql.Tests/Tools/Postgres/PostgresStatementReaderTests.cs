namespace BeaverKnife.ExecuteSql.Tools.Postgres;

public sealed class PostgresStatementReaderTests
{
    [Theory]
    [InlineData("SELECT 1; SELECT 2", "SELECT 1;", " SELECT 2")]
    [InlineData("SELECT ';' /* ; */ -- ;\n; SELECT 2;", "SELECT ';' /* ; */ -- ;\n;", " SELECT 2;")]
    [InlineData("SELECT $$;$$; SELECT $a$;$$;$a$", "SELECT $$;$$;", " SELECT $a$;$$;$a$")]
    [InlineData("SELECT E'\\';'; SELECT 2", "SELECT E'\\';';", " SELECT 2")]
    [InlineData("DO $$ BEGIN PERFORM 1; END $$; SELECT 2", "DO $$ BEGIN PERFORM 1; END $$;", " SELECT 2")]
    [InlineData("CREATE RULE r AS ON INSERT TO t DO ALSO (SELECT 1; SELECT 2); SELECT 3", "CREATE RULE r AS ON INSERT TO t DO ALSO (SELECT 1; SELECT 2);", " SELECT 3")]
    [InlineData("SELECT 1); SELECT 2", "SELECT 1);", " SELECT 2")]
    [InlineData("SELECT 1); SELECT (1; SELECT 2", "SELECT 1);", " SELECT (1; SELECT 2")]
    [InlineData("SELECT (1; SELECT 2", "SELECT (1; SELECT 2")]
    [InlineData("BEGIN; SELECT 1; END; SELECT 2", "BEGIN;", " SELECT 1;", " END;", " SELECT 2")]
    [InlineData(";; SELECT 1;;", " SELECT 1;")]
    public void StatementsAreSplit(string sql, params string[] texts)
    {
        Assert.Equal(texts, PostgresStatementReader.Read(sql).Select(static x => x.Text));
    }

    [Theory]
    [InlineData("CREATE FUNCTION f() RETURNS int BEGIN ATOMIC SELECT 1; SELECT 2; END; SELECT 3")]
    [InlineData("create or replace procedure p() begin atomic insert into t values (case when true then 1 end); select case 1 when 1 then 2 end; end; SELECT 3")]
    [InlineData("CREATE FUNCTION f(a int DEFAULT (1)) RETURNS int LANGUAGE sql AS $$ SELECT 1; $$; SELECT 3")]
    [InlineData("CREATE FUNCTION f(begin int) RETURNS int RETURN 1; SELECT 3")]
    [InlineData("CREATE FUNCTION f() RETURNS int RETURN CASE WHEN true THEN 1 END; SELECT 3")]
    public void RoutineIsOneStatement(string sql)
    {
        var units = PostgresStatementReader.Read(sql);

        Assert.Equal(2, units.Count);
        Assert.Equal("CREATE", units[0].Keyword);
    }

    [Fact]
    public void BlockIsTrackedOnlyInRoutine()
    {
        Assert.Equal(3, PostgresStatementReader.Read("CREATE FUNCTION f() RETURNS int BEGIN ATOMIC SELECT 1; END; BEGIN; SELECT 1").Count);
    }
}
