namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Security.Cryptography;

using BeaverKnife.ExecuteSql.Core.Protocol;

using Microsoft.Data.SqlClient;

internal sealed class SqlServerPlanDatabase : IAsyncLifetime
{
    private readonly string name = $"execute_sql_{Guid.NewGuid():N}";

    private readonly string password = $"Aa1-{RandomNumberGenerator.GetHexString(32)}";

    public string OtherName => $"{name}]2";

    public async ValueTask InitializeAsync()
    {
        if (SqlServerClient.IsAvailable)
        {
            await SetUpAsync($"CREATE DATABASE {name}; CREATE DATABASE [{name}]]2]; CREATE LOGIN {name} WITH PASSWORD = '{password}';", null).ConfigureAwait(true);
            await SetUpAsync(
                $"""
                CREATE TABLE t (id int NOT NULL CONSTRAINT pk_t PRIMARY KEY, a int, b varchar(20), c char(100) DEFAULT 'c');
                INSERT t (id, a, b) SELECT TOP (2000) n, n % 1000, n FROM (SELECT ROW_NUMBER() OVER (ORDER BY (SELECT 1)) AS n FROM sys.all_columns) x;
                CREATE INDEX ix_a ON t (a);
                CREATE USER {name} FOR LOGIN {name};
                GRANT SELECT, INSERT, UPDATE, ALTER ON SCHEMA::dbo TO {name};
                GRANT CREATE TABLE TO {name};
                GO
                CREATE PROCEDURE p @a int AS UPDATE t SET b = 'p' WHERE id = @a; SELECT COUNT(*) AS n FROM t WHERE a = @a;
                """,
                name).ConfigureAwait(true);
            await SetUpAsync($"CREATE TABLE u (id int); CREATE USER {name} FOR LOGIN {name}; GRANT SELECT TO {name}; GRANT SHOWPLAN TO {name};", OtherName).ConfigureAwait(true);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (SqlServerClient.IsAvailable)
        {
            await SetUpAsync($"DROP DATABASE {name}; DROP DATABASE [{name}]]2]; DROP LOGIN {name};", null).ConfigureAwait(true);
        }
    }

    public Task<RequestResult> RunAsync(string sql, PlanMode plan, int maxRows = 0, bool continueOnError = false) =>
        SqlServerClient.RunAsync(sql, continueOnError: continueOnError, maxRows: maxRows, plan: plan, configure: x => x.InitialCatalog = name);

    public Task<RequestResult> RunWithoutPermissionAsync(string sql, PlanMode plan, bool answer = true)
    {
        var input = new RequestInput();
        return SqlServerClient.RunAsync(
            sql,
            input: input,
            written: x =>
            {
                if (x.Contains("\"confirm\"", StringComparison.Ordinal))
                {
                    _ = input.WriteAsync($$"""{"id":7,"confirm":{{(answer ? "true" : "false")}}}""" + "\n");
                }
            },
            plan: plan,
            configure: x =>
            {
                x.InitialCatalog = name;
                x.IntegratedSecurity = false;
                x.UserID = name;
                x.Password = password;
            });
    }

    private static async Task SetUpAsync(string sql, string? database)
    {
        var result = await SqlServerClient.RunAsync(sql, configure: x => x.InitialCatalog = database ?? x.InitialCatalog).ConfigureAwait(true);
        Assert.Empty(result.Events.OfType<ErrorEvent>());
    }
}
