namespace BeaverKnife.ExecuteSql.Tools.MySql;

using System.Data;
using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;
using BeaverKnife.ExecuteSql.Tools.Execution;

using MySqlConnector;

internal sealed class MySqlSession : IDatabaseSession
{
    private const int TransactionInProgress = 1568;

    private const int ViewDenied = 1345;

    private const string Interrupted = "1317";

    private const string ResolvedField = "1276";

    private const int FirstVersion = 1;

    private const int SecondVersion = 2;

    private static readonly TimeSpan TimeoutMargin = TimeSpan.FromMilliseconds(100);

    private readonly MySqlConnection connection;

    private readonly WarningRule warningRule;

    private readonly SessionOptions options;

    private bool canLimit;

    private bool canRepeat = true;

    private bool isRowsMessageWritten;

    public MySqlSession(MySqlConnection connection, IReadOnlyList<ExecutionUnit> units, SessionOptions options)
    {
        this.connection = connection;
        warningRule = new WarningRule(units);
        this.options = options;
        canLimit = (options.Plan == PlanMode.None) && RowLimitRule.CanLimit(units);
    }

    public string Server => $"MySQL {connection.ServerVersion}";

    public ValueTask DisposeAsync() => connection.DisposeAsync();

    public async Task ExecuteAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var tokens = options.Plan == PlanMode.None ? [] : SqlScanner.Scan(unit.Text, SqlSyntax.MySql).ToList();
        var prefix = MySqlExplain.FindPrefix(unit, tokens, options.Plan);
        if ((options.Plan == PlanMode.Estimated) && (prefix is null) && !MySqlExplain.ChangesSession(unit))
        {
            return;
        }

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
            if (prefix is not null)
            {
                await ReadPlanAsync(unit, tokens, prefix, writer, cancellationToken).ConfigureAwait(false);
            }
            else if (options.Plan == PlanMode.Estimated)
            {
                await ChangeSessionAsync(unit, writer, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                canRepeat = canRepeat && (options.Plan == PlanMode.Actual) && MySqlExplain.CanRepeat(unit, tokens);
                await ReadUnitAsync(unit, writer, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (MySqlException ex) when (IsRefused(ex))
        {
            throw new ChangeRefusedException(unit, ex);
        }
        catch (MySqlException ex) when ((ex.ErrorCode == MySqlErrorCode.CommandTimeoutExpired) && !cancellationToken.IsCancellationRequested)
        {
            writer.Write(CreateTimeoutError(unit));
        }
        catch (MySqlException ex) when ((ex.SqlState is not null) && !cancellationToken.IsCancellationRequested)
        {
            writer.Write(StatementError.Create(unit, ex));
        }
    }

    private async Task ReadPlanAsync(ExecutionUnit unit, IReadOnlyList<SqlToken> tokens, string prefix, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var text = await ExplainAsync(unit, prefix, writer, cancellationToken).ConfigureAwait(false);
        var elapsed = watch.Elapsed;
        var warnings = options.Plan == PlanMode.Actual ? await ReadWarningsAsync().ConfigureAwait(false) : [];
        cancellationToken.ThrowIfCancellationRequested();
        if ((options.Plan == PlanMode.Actual) && (FindInterruption(unit, elapsed, warnings) is { } error))
        {
            writer.Write(error);
            return;
        }

        if ((MySqlTreeReader.Read(unit, options.Plan, text) ?? await ReadJsonPlanAsync(unit, writer, cancellationToken).ConfigureAwait(false)) is { } plan)
        {
            writer.Write(plan);
        }

        if (options.Plan == PlanMode.Estimated)
        {
            return;
        }

        if (MySqlExplain.MustExecute(unit, tokens))
        {
            await ReadUnitAsync(unit, writer, cancellationToken).ConfigureAwait(false);
            return;
        }

        WriteWarnings(writer, warnings.FindAll(static x => x.Code != ResolvedField));
        if (!isRowsMessageWritten)
        {
            writer.Write(new MessageEvent(MessageSeverity.Info, "The rows are not shown because 'EXPLAIN ANALYZE' returns only the execution plan."));
            isRowsMessageWritten = true;
        }
    }

    private async Task<string> ExplainAsync(ExecutionUnit unit, string prefix, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var command = CreateCommand(prefix + unit.Text.TrimStart());
        await using var commandScope = command.ConfigureAwait(false);
        try
        {
            return (string)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))!;
        }
        catch (MySqlException ex) when ((ex.Number == ViewDenied) && (options.Plan == PlanMode.Actual) && !writer.HasPlans && (canRepeat || options.IsReadOnly))
        {
            throw new PlanRefusedException(unit, ex.Message);
        }
    }

    private MySqlCommand CreateCommand(string text)
    {
        var command = connection.CreateCommand();
        command.CommandTimeout = options.CommandTimeout;
#pragma warning disable CA2100
        command.CommandText = text;
#pragma warning restore CA2100
        return command;
    }

    private ErrorEvent? FindInterruption(ExecutionUnit unit, TimeSpan elapsed, List<(string Level, string Code, string Text)> warnings)
    {
        if ((options.CommandTimeout > 0) && (elapsed > TimeSpan.FromSeconds(options.CommandTimeout) - TimeoutMargin))
        {
            return CreateTimeoutError(unit);
        }

        return warnings.Find(static x => x.Code == Interrupted) is { Text: { } text } ? unit.CreateError(Interrupted, text) : null;
    }

    private ErrorEvent CreateTimeoutError(ExecutionUnit unit) => unit.CreateError(null, $"The statement exceeded the time limit ({options.CommandTimeout} s).");

    private async Task<PlanEvent?> ReadJsonPlanAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        if (MySqlJsonReader.Read(unit, await ExplainAsync(unit, MySqlExplain.JsonPrefix, writer, cancellationToken).ConfigureAwait(false)) is { } plan)
        {
            return plan;
        }

        await connection.SetJsonVersionAsync(FirstVersion).ConfigureAwait(false);
        try
        {
            return MySqlJsonReader.Read(unit, await ExplainAsync(unit, MySqlExplain.JsonPrefix, writer, cancellationToken).ConfigureAwait(false));
        }
        finally
        {
            await connection.SetJsonVersionAsync(SecondVersion).ConfigureAwait(false);
        }
    }

    private async Task ChangeSessionAsync(ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        await connection.SetReadOnlyAsync(true).ConfigureAwait(false);
        try
        {
            await ReadUnitAsync(unit, writer, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (connection.State == ConnectionState.Open)
            {
                await connection.RollbackAsync().ConfigureAwait(false);
                await connection.SetReadOnlyAsync(false).ConfigureAwait(false);
            }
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
                WriteWarnings(writer, await ReadWarningsAsync().ConfigureAwait(false));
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
        var command = CreateCommand(unit.Text);
        await using var commandScope = command.ConfigureAwait(false);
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
                var cancellation = cancellationToken.Register(command.Cancel);
                await using var cancellationScope = cancellation.ConfigureAwait(false);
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

    private async Task<List<(string Level, string Code, string Text)>> ReadWarningsAsync()
    {
        var warnings = new List<(string Level, string Code, string Text)>();
        var command = connection.CreateCommand();
        await using var commandScope = command.ConfigureAwait(false);
        command.CommandText = "SHOW WARNINGS";
        var reader = await command.ExecuteReaderAsync(CancellationToken.None).ConfigureAwait(false);
        await using var readerScope = reader.ConfigureAwait(false);
        while (await reader.ReadAsync(CancellationToken.None).ConfigureAwait(false))
        {
            warnings.Add((reader.GetString(0), reader.GetValue(1).ToString()!, reader.GetString(2)));
        }

        return warnings;
    }

    private static void WriteWarnings(ExecutionWriter writer, List<(string Level, string Code, string Text)> warnings)
    {
        foreach (var (level, _, text) in warnings)
        {
            writer.Write(CreateMessage(level, text));
        }
    }

    private static MessageEvent CreateMessage(string level, string text) => new(level == "Note" ? MessageSeverity.Info : MessageSeverity.Warning, text);

    private bool IsRefused(MySqlException exception) => options.IsReadOnly && (exception.ErrorCode == MySqlErrorCode.CannotExecuteInReadOnlyTransaction);

    private static bool IsPlan(ExecutionUnit unit) =>
        (unit.Keyword is "EXPLAIN" or "DESCRIBE" or "DESC") && !SqlScanner.Scan(unit.Text, SqlSyntax.MySql).Any(x => x.IsWord(unit.Text, "ANALYZE"));

    private static bool IsCharacterSetChange(ExecutionUnit unit) =>
        (unit.Keyword == "SET") && (unit.Text.Contains("NAMES", StringComparison.OrdinalIgnoreCase) || unit.Text.Contains("CHAR", StringComparison.OrdinalIgnoreCase));

    public async Task<bool> RollbackAsync()
    {
        if ((connection.State != ConnectionState.Open) || (options.Plan == PlanMode.Estimated))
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
