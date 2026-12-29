namespace BeaverKnife.ExecuteSql.Tools.SqlServer;

using System.Data;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Microsoft.Data.SqlClient;

internal sealed class SqlServerSession : IDatabaseSession
{
    private const string JsonColumn = "JSON_F52E2B61-18A1-11d1-B105-00805F49916B";

    private const string XmlColumn = "XML_F52E2B61-18A1-11d1-B105-00805F49916B";

    private readonly SqlConnection connection;

    private readonly RowLimitRule rowLimitRule;

    private readonly PlanRetryRule planRetryRule;

    private readonly SessionOptions options;

    private readonly string initialDatabase;

    private bool isPlanEnabled;

    public SqlServerSession(SqlConnection connection, RowLimitRule rowLimitRule, PlanRetryRule planRetryRule, SessionOptions options)
    {
        this.connection = connection;
        this.rowLimitRule = rowLimitRule;
        this.planRetryRule = planRetryRule;
        this.options = options;
        initialDatabase = connection.Database;
    }

    public string Server => $"SQL Server {connection.ServerVersion}";

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    public async Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        if ((options.Plan != PlanMode.None) && !isPlanEnabled)
        {
            await SetPlanAsync(true, cancellationToken).ConfigureAwait(false);
        }

        string? database = null;
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandTimeout = options.CommandTimeout;
#pragma warning disable CA2100
        command.CommandText = unit.Text;
#pragma warning restore CA2100
        using var observer = new BatchObserver(connection, command, unit, writer, planRetryRule);
        try
        {
            var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await using var readerScope = reader.ConfigureAwait(false);
            var cancellation = cancellationToken.Register(() => Cancel(command));
            await using var cancellationScope = cancellation.ConfigureAwait(false);
            do
            {
                if (reader.FieldCount > 0)
                {
                    observer.StartResult(reader);
                    if ((options.Plan != PlanMode.None) && (reader.GetName(0) == SqlServerPlanReader.ColumnName))
                    {
                        database = WritePlans(reader, writer);
                        continue;
                    }

                    if ((options.Plan == PlanMode.Actual) && !reader.HasRows && !await reader.ReadAsync(cancellationToken).ConfigureAwait(false) && observer.HasResultErrors)
                    {
                        continue;
                    }

                    var schema = await reader.GetColumnSchemaAsync(cancellationToken).ConfigureAwait(false);
                    var columns = schema.Select(ColumnReader.Create).ToArray();
                    if (columns is [{ Column.Name: JsonColumn or XmlColumn }])
                    {
                        WriteDocument(reader, columns[0].Column, observer, writer, cancellationToken);
                    }
                    else if (writer.WriteResult(reader, columns.Select(static x => x.Column).ToArray(), (ordinal, maxLength) => columns[ordinal].Read(reader, ordinal, maxLength), () => (options.Plan == PlanMode.None) && rowLimitRule.CanStop(unit), cancellationToken))
                    {
                        Cancel(command);
                        return;
                    }
                }
            }
            while (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));
        }
        catch (SqlException ex) when (!cancellationToken.IsCancellationRequested)
        {
            observer.Write(ex.Errors);
        }

        if (observer.PlanRefusal is { } message)
        {
            throw new PlanRefusedException(unit, message);
        }

        if ((options.Plan == PlanMode.Estimated) && (database is not null))
        {
            await SetPlanAsync(false, cancellationToken).ConfigureAwait(false);
            await connection.ChangeDatabaseAsync(database, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SetPlanAsync(bool isEnabled, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        if (options.Plan == PlanMode.Actual)
        {
            command.CommandText = "SET STATISTICS XML ON";
        }
        else if (isEnabled)
        {
            command.CommandText = "SET SHOWPLAN_XML ON";
        }
        else
        {
            command.CommandText = "SET SHOWPLAN_XML OFF";
        }

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        isPlanEnabled = options.Plan == PlanMode.Actual;
    }

    private string? WritePlans(SqlDataReader reader, ExecutionWriter writer)
    {
        string? database = null;
        while (reader.Read())
        {
            var plans = new SqlServerPlanReader(reader.GetString(0), initialDatabase);
            foreach (var plan in plans.Read(options.Plan))
            {
                writer.Write(plan);
            }

            database = plans.FindDatabase();
        }

        return database;
    }

    private static void Cancel(SqlCommand command)
    {
        try
        {
            command.Cancel();
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException)
        {
            return;
        }
    }

    private static void WriteDocument(SqlDataReader reader, ResultColumn column, BatchObserver observer, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var text = new StringBuilder();
        var isComplete = false;
        try
        {
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                text.Append(reader.GetString(0));
            }

            isComplete = !observer.HasResultErrors;
        }
        finally
        {
            writer.WriteValue(column, text.ToString(), isComplete);
        }
    }

    public async Task<bool> RollbackAsync()
    {
        if ((connection.State != ConnectionState.Open) || (options.Plan == PlanMode.Estimated))
        {
            return false;
        }

        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SELECT @@TRANCOUNT; IF @@TRANCOUNT > 0 ROLLBACK;";
        return await command.ExecuteScalarAsync(CancellationToken.None).ConfigureAwait(false) is > 0;
    }
}
