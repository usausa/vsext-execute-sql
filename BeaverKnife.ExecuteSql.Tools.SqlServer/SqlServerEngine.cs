namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.SqlClient;

internal sealed class SqlServerEngine : IDatabaseEngine
{
    public DatabaseProvider Provider => DatabaseProvider.SqlServer;

    public SqlSyntax Syntax => SqlSyntax.SqlServer;

    public (string Singular, string Plural) UnitName => ("batch", "batches");

    public bool SupportsPlans => true;

    public IReadOnlyList<ExecutionUnit> Split(string sql) => BatchReader.Read(sql);

    public IReadOnlyList<StatementChange> FindChanges(ExecutionUnit unit) => SqlServerChangeFinder.Find(unit);

    public DatabaseTarget GetTarget(string connectionString)
    {
        var builder = ConnectionStringReader.Read<SqlConnectionStringBuilder>(connectionString);
        return new DatabaseTarget(builder.DataSource, String.IsNullOrEmpty(builder.InitialCatalog) ? null : builder.InitialCatalog);
    }

    public async Task<IDatabaseSession> OpenAsync(string connectionString, IReadOnlyList<ExecutionUnit> units, SessionOptions options, CancellationToken cancellationToken)
    {
        var builder = ConnectionStringReader.Read<SqlConnectionStringBuilder>(connectionString);
        builder.Pooling = false;
        var connection = new SqlConnection(builder.ConnectionString)
        {
            FireInfoMessageEventOnUserErrors = true
        };
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (SqlException ex)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            throw new ConnectionException(BatchError.GetCode(ex.Number), $"Cannot connect to '{builder.DataSource}'.", ex);
        }

        return new SqlServerSession(connection, new RowLimitRule(units), new PlanRetryRule(units, options.Plan), options);
    }
}
