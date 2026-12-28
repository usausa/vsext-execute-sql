namespace BeaverKnife.ExecuteSql.Tools.Execution;

using System.Diagnostics;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Output;

internal sealed class ExecutionRunner
{
    private const string NothingExecuted = "Nothing was executed.";

    private readonly IDatabaseEngine engine;

    private readonly string toolVersion;

    private readonly Action<string> changeDirectory;

    private readonly Func<ConfirmEvent, CancellationToken, Task<bool>> confirm;

    public ExecutionRunner(IDatabaseEngine engine, string toolVersion, Action<string> changeDirectory, Func<ConfirmEvent, CancellationToken, Task<bool>> confirm)
    {
        this.engine = engine;
        this.toolVersion = toolVersion;
        this.changeDirectory = changeDirectory;
        this.confirm = confirm;
    }

    public async Task<ExecutionOutcome> RunAsync(ExecuteRequest request, IExecutionOutput output, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var writer = new ExecutionWriter(output, request.MaxRows, request.MaxCellLength);
        await using var writerScope = writer.ConfigureAwait(false);
        ExecutionOutcome outcome;
        try
        {
            outcome = await ExecuteAsync(request, writer, watch, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            outcome = ExecutionOutcome.Canceled;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            writer.Write(new ErrorEvent(GetCode(ex), GetMessage(ex)));
            outcome = ExecutionOutcome.NotExecuted;
        }

        writer.Write(new EndEvent(GetStatus(outcome), Math.Round(watch.Elapsed.TotalMilliseconds, 1)));
        return outcome;
    }

    private async Task<ExecutionOutcome> ExecuteAsync(ExecuteRequest request, ExecutionWriter writer, Stopwatch watch, CancellationToken cancellationToken)
    {
        if (request.Plan != PlanMode.None)
        {
            throw new NotSupportedException($"Execution plans are not supported. {NothingExecuted}");
        }

        var units = engine.Split(request.Sql);
        if (FindUnsupported(request.Sql, units) is { } error)
        {
            writer.Write(error);
            return ExecutionOutcome.SqlFailed;
        }

        if (units.Count == 0)
        {
            writer.Write(new MessageEvent(MessageSeverity.Info, "There is no statement to execute."));
            return ExecutionOutcome.Succeeded;
        }

        if ((CreateConfirm(request, units) is { } value) && !await confirm(value, cancellationToken).ConfigureAwait(false))
        {
            return ExecutionOutcome.Canceled;
        }

        changeDirectory(request.BaseDirectory);
        var session = await engine.OpenAsync(request.ConnectionString, units, request.CommandTimeout, cancellationToken).ConfigureAwait(false);
        await using var sessionScope = session.ConfigureAwait(false);
        writer.Write(new StartEvent(request.Id, ProtocolVersion.Current, toolVersion, session.Server));
        watch.Restart();
        await ExecuteUnitsAsync(session, units, request.ContinueOnError, writer, cancellationToken).ConfigureAwait(false);
        return writer.HasErrors ? ExecutionOutcome.SqlFailed : ExecutionOutcome.Succeeded;
    }

    private ErrorEvent? FindUnsupported(string sql, IReadOnlyList<ExecutionUnit> units)
    {
        var index = sql.IndexOf('\0', StringComparison.Ordinal);
        if (index >= 0)
        {
            return ExecutionUnit.CreateError(sql, index, null, $"The SQL contains a NUL character. {NothingExecuted}");
        }

        return ToolLineReader.Find(sql, units, engine.Syntax) is var (offset, command)
            ? ExecutionUnit.CreateError(sql, offset, null, $"'{command}' is a command of another tool. {NothingExecuted}")
            : null;
    }

    private ConfirmEvent? CreateConfirm(ExecuteRequest request, IEnumerable<ExecutionUnit> units)
    {
        if (request.Confirm == ConfirmMode.Never)
        {
            return null;
        }

        var changes = units.SelectMany(engine.FindChanges).Where(x => (request.Confirm == ConfirmMode.Changes) || x.IsWithoutWhere).ToList();
        if (changes.Count == 0)
        {
            return null;
        }

        var target = engine.GetTarget(request.ConnectionString);
        var reason = changes.Exists(static x => x.IsWithoutWhere) ? ConfirmReason.WithoutWhere : ConfirmReason.Changes;
        return new ConfirmEvent(request.Id, reason, changes.Select(static x => x.Keyword).Distinct().ToList(), target.DataSource, target.Database);
    }

    private async Task ExecuteUnitsAsync(IDatabaseSession session, IReadOnlyList<ExecutionUnit> units, bool continueOnError, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        var rest = units.Sum(static x => (long)x.Count);
        try
        {
            foreach (var unit in units.SelectMany(static x => Enumerable.Repeat(x, x.Count)).TakeWhile(_ => continueOnError || !writer.HasErrors))
            {
                rest--;
                await ExecuteUnitAsync(session, unit, writer, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
        finally
        {
            WriteSkipped(writer, rest);
            if (await session.RollbackAsync().ConfigureAwait(false))
            {
                writer.Write(new MessageEvent(MessageSeverity.Warning, "The transaction was rolled back because it was not committed."));
            }
        }
    }

    private static async Task ExecuteUnitAsync(IDatabaseSession session, ExecutionUnit unit, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        try
        {
            await session.ExecuteAsync(unit, writer, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.Write(unit.CreateError(null, GetMessage(ex)));
        }
    }

    private void WriteSkipped(ExecutionWriter writer, long count)
    {
        if (count > 0)
        {
            writer.Write(new MessageEvent(MessageSeverity.Warning, count == 1 ? $"1 {engine.UnitName.Singular} was not executed." : $"{count} {engine.UnitName.Plural} were not executed."));
        }
    }

    private static string? GetCode(Exception exception) => (exception as ConnectionException)?.Code;

    private static string GetMessage(Exception exception)
    {
        var message = exception.Message;
        for (var inner = exception.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (!message.Contains(inner.Message, StringComparison.Ordinal))
            {
                message = $"{message} {inner.Message}";
            }
        }

        return message;
    }

    private static ExecutionStatus GetStatus(ExecutionOutcome outcome) => outcome switch
    {
        ExecutionOutcome.Succeeded => ExecutionStatus.Ok,
        ExecutionOutcome.Canceled => ExecutionStatus.Canceled,
        _ => ExecutionStatus.Error
    };
}
