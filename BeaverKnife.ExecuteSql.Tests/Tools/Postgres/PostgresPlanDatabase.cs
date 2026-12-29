namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class PostgresPlanDatabase : IAsyncLifetime
{
    private readonly string name = $"execute_sql_{Guid.NewGuid():N}";

    public async ValueTask InitializeAsync()
    {
        if (PostgresClient.IsAvailable)
        {
            await SetUpAsync(
                $"""
                CREATE SCHEMA {name};
                SET search_path = {name};
                CREATE TABLE t (id int PRIMARY KEY, a int, b text);
                INSERT INTO t SELECT n, n % 100, n FROM generate_series(1, 2000) AS n;
                CREATE INDEX ix_a ON t (a);
                CREATE TABLE u (id int);
                CREATE TABLE v (id int);
                CREATE RULE r AS ON INSERT TO v DO ALSO INSERT INTO u VALUES (NEW.id);
                CREATE FUNCTION f() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RETURN NEW; END $$;
                CREATE TRIGGER g BEFORE INSERT ON u FOR EACH ROW EXECUTE FUNCTION f();
                ANALYZE t;
                """).ConfigureAwait(true);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (PostgresClient.IsAvailable)
        {
            await SetUpAsync($"SET client_min_messages = warning; DROP SCHEMA {name} CASCADE;").ConfigureAwait(true);
        }
    }

    public Task<RequestResult> RunAsync(string sql, PlanMode plan, bool continueOnError = false, int commandTimeout = 30, int maxRows = 0, ConfirmMode confirm = ConfirmMode.Never, string options = "", RequestInput? input = null, Action<string>? written = null) =>
        PostgresClient.RunAsync(sql, continueOnError: continueOnError, commandTimeout: commandTimeout, maxRows: maxRows, confirm: confirm, options: $";Options=-c search_path={name}{options}", input: input, written: written, plan: plan);

    private static async Task SetUpAsync(string sql)
    {
        var result = await PostgresClient.RunAsync(sql).ConfigureAwait(true);
        Assert.Empty(result.Events.OfType<ErrorEvent>());
    }
}
