namespace BeaverKnife.ExecuteSql.Tools.MySql;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using MySqlConnector;

internal sealed class MySqlEngine : IDatabaseEngine
{
    private const uint DefaultPort = 3306;

    public DatabaseProvider Provider => DatabaseProvider.MySql;

    public SqlSyntax Syntax => SqlSyntax.MySql;

    public (string Singular, string Plural) UnitName => ("statement", "statements");

    public bool SupportsPlans => false;

    public IReadOnlyList<ExecutionUnit> Split(string sql) => MySqlStatementReader.Read(sql);

    public IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit) => MySqlChangeFinder.Find(unit);

    public DatabaseTarget GetTarget(string connectionString)
    {
        var builder = ReadConnectionString(connectionString);
        return new DatabaseTarget(GetAddress(builder), String.IsNullOrEmpty(builder.Database) ? null : builder.Database);
    }

    public async Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, SessionOptions options, CancellationToken cancellationToken)
    {
        var builder = ReadConnectionString(connectionString);
        builder.Pooling = false;
        builder.AllowUserVariables = true;
        builder.AllowZeroDateTime = true;
        builder.ConvertZeroDateTime = false;
        builder.TreatTinyAsBoolean = false;
        builder.OldGuids = false;
        builder.GuidFormat = MySqlGuidFormat.None;
        var connection = new MySqlConnection(builder.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            if (options.IsReadOnly)
            {
                await connection.SetReadOnlyAsync(true).ConfigureAwait(false);
            }
        }
        catch (MySqlException ex)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var text = $"Cannot connect to '{GetAddress(builder)}'.";
            throw ex.SqlState is null ? new ConnectionException(null, text, ex) : new ConnectionException(StatementError.GetCode(ex), $"{text} {ex.Message}", null);
        }

        return new MySqlSession(connection, units, options.IsReadOnly, options.CommandTimeout);
    }

    private static MySqlConnectionStringBuilder ReadConnectionString(string connectionString)
    {
        var builder = ConnectionStringReader.Read<MySqlConnectionStringBuilder>(connectionString);
        return String.IsNullOrEmpty(builder.Server) ? throw new ConnectionException(null, "'Server' is not set in the connection string.", null) : builder;
    }

    private static string GetAddress(MySqlConnectionStringBuilder builder) =>
        builder.Port == DefaultPort ? builder.Server : $"{builder.Server}:{builder.Port}";
}
