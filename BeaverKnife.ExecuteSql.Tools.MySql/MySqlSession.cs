namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Data;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using MySqlConnector;

internal sealed class MySqlSession : IDatabaseSession
{
    private const int TransactionInProgress = 1568;

    private readonly MySqlConnection connection;

    private readonly WarningRule warningRule;

    private readonly bool isReadOnly;

    private readonly int commandTimeout;

    private bool canLimit;

    public MySqlSession(MySqlConnection connection, IReadOnlyList<ExecutionUnit> units, bool isReadOnly, int commandTimeout)
    {
        this.connection = connection;
        warningRule = new WarningRule(units);
        this.isReadOnly = isReadOnly;
        this.commandTimeout = commandTimeout;
        canLimit = RowLimitRule.CanLimit(units);
    }

    public string Server => $"MySQL {connection.ServerVersion}";

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    public async Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        if (StatementError.FindUnsupported(unit) is { } error)
        {
            writer.Write(error);
            return;
        }

        if (canLimit && (writer.MaxRows > 0))
        {
            await connection.SetRowLimitAsync(writer.MaxRows + 1L).ConfigureAwait(false);
            writer.IsLimitedByServer = true;
            canLimit = false;
        }

        try
        {
            await ReadUnitAsync(unit, writer, cancellationToken).ConfigureAwait(false);
        }
        catch (MySqlException ex) when (IsRefused(ex))
        {
            throw new ChangeRefusedException(unit, ex);
        }
        catch (MySqlException ex) when ((ex.ErrorCode == MySqlErrorCode.CommandTimeoutExpired) && !cancellationToken.IsCancellationRequested)
        {
            writer.Write(unit.CreateError(null, $"The statement exceeded the time limit ({commandTimeout} s)."));
        }
        catch (MySqlException ex) when ((ex.SqlState is not null) && !cancellationToken.IsCancellationRequested)
        {
            writer.Write(StatementError.Create(unit, ex));
        }
    }

    private async Task ReadUnitAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        try
        {
            await ReadWithRuleAsync(unit, writer, cancellationToken).ConfigureAwait(false);
        }
        catch (MySqlException ex) when (IsRefused(ex) && IsPlan(unit))
        {
            await connection.SetReadOnlyAsync(false).ConfigureAwait(false);
            try
            {
                await ReadWithRuleAsync(unit, writer, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                await connection.SetReadOnlyAsync(true).ConfigureAwait(false);
            }
        }

        if (IsCharacterSetChange(unit))
        {
            await connection.ResetCharacterSetAsync().ConfigureAwait(false);
        }
    }

    private async Task ReadWithRuleAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        if (warningRule.CanRead(unit))
        {
            await ReadWithWarningsAsync(unit, writer, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await ReadAsync(unit, writer, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ReadWithWarningsAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        connection.InfoMessage += OnInfoMessage;
        try
        {
            if (await ReadAsync(unit, writer, cancellationToken).ConfigureAwait(false))
            {
                await WriteWarningsAsync(writer).ConfigureAwait(false);
            }
        }
        finally
        {
            connection.InfoMessage -= OnInfoMessage;
        }

        void OnInfoMessage(object sender, MySqlInfoMessageEventArgs e)
        {
            foreach (var error in e.Errors)
            {
                writer.Write(CreateMessage(error.Level, error.Message));
            }
        }
    }

    private async Task<bool> ReadAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandTimeout = commandTimeout;
#pragma warning disable CA2100
        command.CommandText = unit.Text;
#pragma warning restore CA2100
        var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        await using var readerScope = reader.ConfigureAwait(false);
        var hasResult = false;
        do
        {
            if (reader.FieldCount > 0)
            {
                hasResult = true;
                var schema = await reader.GetColumnSchemaAsync(cancellationToken).ConfigureAwait(false);
                var columns = schema.Select(static x => ColumnReader.Create((MySqlDbColumn)x)).ToList();
                using var cancellation = cancellationToken.Register(command.Cancel);
                writer.WriteResult(reader, columns.ConvertAll(static x => x.Column), (ordinal, maxLength) => columns[ordinal].Read(reader, ordinal, maxLength), static () => false, cancellationToken);
            }
        }
        while (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));

        if (HasRowCount(unit, reader.RecordsAffected))
        {
            writer.Write(new AffectedEvent(reader.RecordsAffected, unit.Keyword));
        }

        return hasResult;
    }

    private static bool HasRowCount(ExecutionUnit unit, int count) => unit.Keyword switch
    {
        "INSERT" or "UPDATE" or "DELETE" or "REPLACE" or "LOAD" => true,
        "ALTER" or "DROP" => false,
        "CREATE" => (count > 0) && !IsDatabaseDefinition(unit.Text),
        _ => count > 0
    };

    private static bool IsDatabaseDefinition(string text) =>
        SqlScanner.Scan(text, SqlSyntax.MySql).Where(static x => x.Kind == SqlTokenKind.Word).Skip(1).Take(1).Any(x => x.IsWord(text, "DATABASE") || x.IsWord(text, "SCHEMA"));

    private async Task WriteWarningsAsync(ExecutionWriter writer)
    {
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SHOW WARNINGS";
        var reader = await command.ExecuteReaderAsync(CancellationToken.None).ConfigureAwait(false);
        await using var readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(CancellationToken.None).ConfigureAwait(false))
        {
            writer.Write(CreateMessage(reader.GetString(0), reader.GetString(2)));
        }
    }

    private static MessageEvent CreateMessage(string level, string text) => new(level == "Note" ? MessageSeverity.Info : MessageSeverity.Warning, text);

    private bool IsRefused(MySqlException exception) => isReadOnly && (exception.ErrorCode == MySqlErrorCode.CannotExecuteInReadOnlyTransaction);

    private static bool IsPlan(ExecutionUnit unit) =>
        (unit.Keyword is "EXPLAIN" or "DESCRIBE" or "DESC") && !SqlScanner.Scan(unit.Text, SqlSyntax.MySql).Any(x => x.IsWord(unit.Text, "ANALYZE"));

    private static bool IsCharacterSetChange(ExecutionUnit unit) =>
        (unit.Keyword == "SET") && (unit.Text.Contains("NAMES", StringComparison.OrdinalIgnoreCase) || unit.Text.Contains("CHAR", StringComparison.OrdinalIgnoreCase));

    public async Task<bool> RollbackAsync()
    {
        if (connection.State != ConnectionState.Open)
        {
            return false;
        }

        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SET TRANSACTION READ WRITE";
        if (await ExecuteAsync(command).ConfigureAwait(false) != TransactionInProgress)
        {
            return false;
        }

        command.CommandText = "ROLLBACK";
        await ExecuteAsync(command).ConfigureAwait(false);
        return true;
    }

    private static async Task<int> ExecuteAsync(MySqlCommand command)
    {
        try
        {
            await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
            return 0;
        }
        catch (MySqlException ex)
        {
            return ex.Number;
        }
    }
}
