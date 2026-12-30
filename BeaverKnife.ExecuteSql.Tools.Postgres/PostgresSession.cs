namespace BeaverKnife.ExecuteSql.Tools.Postgres;

using System.Data;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using Npgsql;

internal sealed class PostgresSession : IDatabaseSession
{
    public const string ClientEncoding = "UTF8";

    private const int MaxCommandTimeout = 4294967;

    private readonly NpgsqlDataSource dataSource;

    private readonly NpgsqlConnection connection;

    private readonly RowLimitRule rowLimitRule;

    private readonly SessionOptions options;

    private bool isRowsMessageWritten;

    public PostgresSession(NpgsqlDataSource dataSource, NpgsqlConnection connection, SessionOptions options)
    {
        this.dataSource = dataSource;
        this.connection = connection;
        rowLimitRule = new RowLimitRule(dataSource, connection);
        this.options = options;
    }

    public string Server => $"PostgreSQL {connection.ServerVersion.Split(' ')[0]}";

    public async ValueTask DisposeAsync()
    {
        await connection.DisposeAsync().ConfigureAwait(false);
        await dataSource.DisposeAsync().ConfigureAwait(false);
    }

    public async Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var tokens = SqlScanner.Scan(unit.Text, SqlSyntax.Postgres).ToList();
        var prefix = PostgresExplain.FindPrefix(unit, tokens, options.Plan);
        if ((options.Plan == PlanMode.Estimated) && (prefix is null) && !PostgresExplain.ChangesSession(unit, tokens))
        {
            return;
        }

        if (StatementError.FindUnsupported(unit, tokens) is { } error)
        {
            writer.Write(error);
            return;
        }

        rowLimitRule.Track(unit.Text, tokens);
        connection.Notice += OnNotice;
        try
        {
            await (prefix is null ? ReadAsync(unit, writer, cancellationToken) : ReadPlanAsync(unit, prefix, writer, cancellationToken)).ConfigureAwait(false);
            if (PostgresTokens.IsTypeDefinition(unit.Text, tokens))
            {
                await connection.ReloadTypesAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (PostgresException ex) when (options.IsReadOnly && (ex.SqlState == PostgresErrorCodes.ReadOnlySqlTransaction))
        {
            throw new ChangeRefusedException(unit, ex);
        }
        catch (PostgresException ex) when (!cancellationToken.IsCancellationRequested)
        {
            writer.Write(StatementError.Create(unit, ex, prefix?.Length ?? 0));
        }
        catch (NpgsqlException ex) when ((ex.InnerException is TimeoutException) && !cancellationToken.IsCancellationRequested)
        {
            writer.Write(unit.CreateError(null, $"The statement exceeded the time limit ({options.CommandTimeout} s)."));
        }
        finally
        {
            connection.Notice -= OnNotice;
        }

        await ResetClientEncodingAsync(writer).ConfigureAwait(false);

        void OnNotice(object sender, NpgsqlNoticeEventArgs e) => writer.Write(CreateMessage(e.Notice));
    }

    private async Task ReadAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var command = CreateCommand(unit.Text);
        await using var commandScope = command.ConfigureAwait(false);
        var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await using var readerScope = reader.ConfigureAwait(false);
        if (((reader.FieldCount > 0) || reader.HasRows) && WriteResult(command, reader, unit, writer, cancellationToken))
        {
            command.Cancel();
            return;
        }

        await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
        if (reader.RecordsAffected >= 0)
        {
            writer.Write(new AffectedEvent(reader.RecordsAffected, unit.Keyword));
        }
    }

    private NpgsqlCommand CreateCommand(string text)
    {
        var command = connection.CreateCommand();
        command.AllResultTypesAreUnknown = true;
        command.CommandTimeout = Math.Min(options.CommandTimeout, MaxCommandTimeout);
#pragma warning disable CA2100
        command.CommandText = text;
#pragma warning restore CA2100
        return command;
    }

    private bool WriteResult(NpgsqlCommand command, NpgsqlDataReader reader, ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        using var cancellation = cancellationToken.Register(command.Cancel);
        return writer.WriteResult(reader, ColumnReader.Read(reader), (ordinal, maxLength) => ReadValue(reader, ordinal, maxLength), () => rowLimitRule.CanStop(unit), cancellationToken);
    }

    private static CellValue ReadValue(NpgsqlDataReader reader, int ordinal, int maxLength) =>
        reader.IsDBNull(ordinal) ? default : CellValue.FromText(reader.GetString(ordinal), maxLength);

    private async Task ReadPlanAsync(ExecutionUnit unit, string prefix, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var command = CreateCommand(prefix + unit.Text);
        await using var commandScope = command.ConfigureAwait(false);
        var text = (string)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
        var plans = PostgresPlanReader.Read(unit, options.Plan, text);
        foreach (var plan in plans)
        {
            writer.Write(plan);
        }

        if ((options.Plan == PlanMode.Actual) && !isRowsMessageWritten && PostgresExplain.ReturnsRows(unit) && plans.Any(static x => x.Statement.Root.Properties.Any(static y => y.Name == "Output")))
        {
            writer.Write(new MessageEvent(MessageSeverity.Info, "The rows are not shown because 'EXPLAIN ANALYZE' returns only the execution plan."));
            isRowsMessageWritten = true;
        }
    }

    private static MessageEvent CreateMessage(PostgresNotice notice) =>
        new(notice.InvariantSeverity == "WARNING" ? MessageSeverity.Warning : MessageSeverity.Info, StatementError.FormatText(notice.MessageText, ("DETAIL", notice.Detail), ("HINT", notice.Hint)));

    private async Task ResetClientEncodingAsync(ExecutionWriter writer)
    {
        if (connection.State != ConnectionState.Open)
        {
            return;
        }

        if (!connection.PostgresParameters.TryGetValue("client_encoding", out var encoding) || (encoding == ClientEncoding))
        {
            return;
        }

        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = $"SET client_encoding = '{ClientEncoding}'";
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        writer.Write(new MessageEvent(MessageSeverity.Info, $"'client_encoding' was changed back from '{encoding}' to '{ClientEncoding}'."));
    }

    public async Task<bool> RollbackAsync()
    {
        if ((connection.State != ConnectionState.Open) || (options.Plan == PlanMode.Estimated))
        {
            return false;
        }

        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SAVEPOINT execute_sql";
        if (await ExecuteAsync(command).ConfigureAwait(false) is not (null or PostgresErrorCodes.InFailedSqlTransaction))
        {
            return false;
        }

        command.CommandText = "ROLLBACK";
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
        return true;
    }

    private static async Task<string?> ExecuteAsync(NpgsqlCommand command)
    {
        try
        {
            await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
            return null;
        }
        catch (PostgresException ex)
        {
            return ex.SqlState;
        }
    }
}
