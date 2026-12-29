namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class MySqlPlanDatabase : IAsyncLifetime
{
    private readonly string userName = $"u{Guid.NewGuid():N}"[..32];

    private readonly string password = $"{Guid.NewGuid():N}";

    public string Name { get; } = $"execute_sql_{Guid.NewGuid():N}";

    public string LimitedUser => $";User ID={userName};Password={password}";

    public async ValueTask InitializeAsync()
    {
        if (MySqlClient.IsAvailable)
        {
            await SetUpAsync(
                $"""
                CREATE DATABASE {Name};
                USE {Name};
                CREATE TABLE t (id int PRIMARY KEY, a int, b varchar(40), KEY ix_a (a));
                INSERT INTO t WITH RECURSIVE s AS (SELECT 1 AS n UNION ALL SELECT n + 1 FROM s WHERE n < 900) SELECT n, n % 10, n FROM s;
                CREATE TABLE u (id int PRIMARY KEY AUTO_INCREMENT, v bigint);
                INSERT INTO u (v) VALUES (100);
                CREATE TABLE w LIKE u;
                CREATE FUNCTION f(x int) RETURNS int DETERMINISTIC BEGIN INSERT INTO u (v) VALUES (x); RETURN x; END;
                CREATE PROCEDURE p() BEGIN INSERT INTO u (v) VALUES (1); DELETE FROM t; END;
                CREATE VIEW x AS SELECT id FROM t WHERE a < 5;
                ANALYZE TABLE t;
                CREATE USER {userName} IDENTIFIED BY '{password}';
                GRANT SELECT, EXECUTE, CREATE TEMPORARY TABLES ON {Name}.* TO {userName};
                """).ConfigureAwait(true);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (MySqlClient.IsAvailable)
        {
            await SetUpAsync($"DROP DATABASE {Name}; DROP USER {userName};").ConfigureAwait(true);
        }
    }

    public Task<RequestResult> RunAsync(string sql, PlanMode plan, bool continueOnError = false, int commandTimeout = 30, int maxRows = 0, ConfirmMode confirm = ConfirmMode.Never, string options = "", RequestInput? input = null, Action<string>? written = null) =>
        MySqlClient.RunAsync(sql, continueOnError: continueOnError, commandTimeout: commandTimeout, maxRows: maxRows, confirm: confirm, options: $";Database={Name}{options}", input: input, written: written, plan: plan);

    private static async Task SetUpAsync(string sql)
    {
        var result = await MySqlClient.RunAsync(sql).ConfigureAwait(true);
        Assert.Empty(result.Events.OfType<ErrorEvent>());
    }
}
