namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Npgsql;

internal sealed class PostgresEngine : IDatabaseEngine
{
    private const string RewritingSwitch = "Npgsql.EnableSqlRewriting";

    public DatabaseProvider Provider => DatabaseProvider.Postgres;

    public SqlSyntax Syntax => SqlSyntax.Postgres;

    public (string Singular, string Plural) UnitName => ("statement", "statements");

    public bool SupportsPlans => true;

    public IReadOnlyList<ExecutionUnit> Split(string sql) => PostgresStatementReader.Read(sql);

    public IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit) => PostgresChangeFinder.Find(unit);

    public DatabaseTarget GetTarget(string connectionString)
    {
        var builder = ReadConnectionString(connectionString);
        return new DatabaseTarget(GetAddress(builder), String.IsNullOrEmpty(builder.Database) ? null : builder.Database);
    }

    public async Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, SessionOptions options, CancellationToken cancellationToken)
    {
        AppContext.SetSwitch(RewritingSwitch, false);
        var builder = ReadConnectionString(connectionString);
        builder.Pooling = false;
        builder.IncludeErrorDetail = true;
        builder.Encoding = PostgresSession.ClientEncoding;
        builder.ClientEncoding = PostgresSession.ClientEncoding;
        try
        {
            return await OpenSessionAsync(builder, options, cancellationToken).ConfigureAwait(false);
        }
        catch (NpgsqlException ex)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var text = $"Cannot connect to '{GetAddress(builder)}'.";
            throw ex is PostgresException error ? new ConnectionException(error.SqlState, $"{text} {error.MessageText}", null) : new ConnectionException(null, text, ex);
        }
    }

    private static async Task<PostgresSession> OpenSessionAsync(NpgsqlConnectionStringBuilder builder, SessionOptions options, CancellationToken cancellationToken)
    {
        var connectionString = builder.ConnectionString;
        if (options.IsReadOnly || (options.Plan == PlanMode.Estimated))
        {
            builder.Options = $"{builder.Options ?? Environment.GetEnvironmentVariable("PGOPTIONS")} -c default_transaction_read_only=on";
        }

        try
        {
            return await ConnectAsync(builder.ConnectionString, options, cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException ex) when ((options.Plan == PlanMode.Estimated) && (ex.SqlState == PostgresErrorCodes.ProtocolViolation))
        {
            return await ConnectAsync(connectionString, options, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<PostgresSession> ConnectAsync(string connectionString, SessionOptions options, CancellationToken cancellationToken)
    {
        var dataSource = new NpgsqlSlimDataSourceBuilder(connectionString).EnableTransportSecurity().EnableIntegratedSecurity().Build();
        var connection = dataSource.CreateConnection();
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await SetConnectionCheckAsync(connection, cancellationToken).ConfigureAwait(false);
        }
        catch (NpgsqlException)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            await dataSource.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        return new PostgresSession(dataSource, connection, options);
    }

    private static async Task SetConnectionCheckAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SET client_connection_check_interval = 500";
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (PostgresException)
        {
            return;
        }
    }

    private static NpgsqlConnectionStringBuilder ReadConnectionString(string connectionString)
    {
        var builder = ConnectionStringReader.Read<NpgsqlConnectionStringBuilder>(connectionString);
        return String.IsNullOrEmpty(builder.Host) ? throw new ConnectionException(null, "'Host' is not set in the connection string.", null) : builder;
    }

    private static string GetAddress(NpgsqlConnectionStringBuilder builder) =>
        builder.Port == NpgsqlConnection.DefaultPort ? builder.Host! : $"{builder.Host}:{builder.Port}";
}
