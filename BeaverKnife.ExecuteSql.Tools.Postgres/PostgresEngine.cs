namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Npgsql;

internal sealed class PostgresEngine : IDatabaseEngine
{
    private const string RewritingSwitch = "Npgsql.EnableSqlRewriting";

    public DatabaseProvider Provider => DatabaseProvider.Postgres;

    public SqlSyntax Syntax => SqlSyntax.Postgres;

    public (string Singular, string Plural) UnitName => ("statement", "statements");

    public IReadOnlyList<ExecutionUnit> Split(string sql) => PostgresStatementReader.Read(sql);

    public IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit) => PostgresChangeFinder.Find(unit);

    public DatabaseTarget GetTarget(string connectionString)
    {
        var builder = ReadConnectionString(connectionString);
        return new DatabaseTarget(GetAddress(builder), String.IsNullOrEmpty(builder.Database) ? null : builder.Database);
    }

    public async Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, int commandTimeout, CancellationToken cancellationToken)
    {
        AppContext.SetSwitch(RewritingSwitch, false);
        var builder = ReadConnectionString(connectionString);
        builder.Pooling = false;
        builder.IncludeErrorDetail = true;
        var dataSource = new NpgsqlSlimDataSourceBuilder(builder.ConnectionString).EnableTransportSecurity().EnableIntegratedSecurity().Build();
        var connection = dataSource.CreateConnection();
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (NpgsqlException ex)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            await dataSource.DisposeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var text = $"Cannot connect to '{GetAddress(builder)}'.";
            throw ex is PostgresException error ? new ConnectionException(error.SqlState, $"{text} {error.MessageText}", null) : new ConnectionException(null, text, ex);
        }

        return new PostgresSession(dataSource, connection, commandTimeout);
    }

    private static NpgsqlConnectionStringBuilder ReadConnectionString(string connectionString)
    {
        var builder = ConnectionStringReader.Read<NpgsqlConnectionStringBuilder>(connectionString);
        return String.IsNullOrEmpty(builder.Host) ? throw new ConnectionException(null, "'Host' is not set in the connection string.", null) : builder;
    }

    private static string GetAddress(NpgsqlConnectionStringBuilder builder) =>
        builder.Port == NpgsqlConnection.DefaultPort ? builder.Host! : $"{builder.Host}:{builder.Port}";
}
