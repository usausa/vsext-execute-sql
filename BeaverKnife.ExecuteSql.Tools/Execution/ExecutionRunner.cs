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

    public ExecutionRunner(IDatabaseEngine engine, string toolVersion, Action<string> changeDirectory)
    {
        this.engine = engine;
        this.toolVersion = toolVersion;
        this.changeDirectory = changeDirectory;
    }

    public async Task<ExecutionOutcome> RunAsync(ExecuteRequest request, IExecutionOutput output, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var writer = new ExecutionWriter(output);
        await using var writerScope = writer.ConfigureAwait(false);
        ExecutionOutcome outcome;
        try
        {
            outcome = await ExecuteAsync(request, writer, watch, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            writer.Write(new ErrorEvent((ex as ConnectionException)?.Code, GetMessage(ex)));
            outcome = ExecutionOutcome.NotExecuted;
        }

        var status = outcome == ExecutionOutcome.Succeeded ? ExecutionStatus.Ok : ExecutionStatus.Error;
        writer.Write(new EndEvent(status, Math.Round(watch.Elapsed.TotalMilliseconds, 1)));
        return outcome;
    }

    private async Task<ExecutionOutcome> ExecuteAsync(ExecuteRequest request, ExecutionWriter writer, Stopwatch watch, CancellationToken cancellationToken)
    {
        if (request.Plan != PlanMode.None)
        {
            throw new NotSupportedException($"Execution plans are not supported. {NothingExecuted}");
        }

        if (FindUnsupported(request.Sql) is { } error)
        {
            writer.Write(error);
            return ExecutionOutcome.SqlFailed;
        }

        var units = engine.Split(request.Sql);
        if (units.Count == 0)
        {
            writer.Write(new MessageEvent(MessageSeverity.Info, "There is no statement to execute."));
            return ExecutionOutcome.Succeeded;
        }

        changeDirectory(request.BaseDirectory);
        var session = await engine.OpenAsync(request.ConnectionString, request.CommandTimeout, cancellationToken).ConfigureAwait(false);
        await using var sessionScope = session.ConfigureAwait(false);
        writer.Write(new StartEvent(request.Id, ProtocolVersion.Current, toolVersion, session.Server));
        watch.Restart();
        await ExecuteUnitsAsync(session, units, request.ContinueOnError, writer, cancellationToken).ConfigureAwait(false);
        return writer.HasErrors ? ExecutionOutcome.SqlFailed : ExecutionOutcome.Succeeded;
    }

    private static ErrorEvent? FindUnsupported(string sql)
    {
        var index = sql.IndexOf('\0', StringComparison.Ordinal);
        if (index >= 0)
        {
            return ExecutionUnit.CreateError(sql, index, null, $"The SQL contains a NUL character. {NothingExecuted}");
        }

        return ToolLineReader.Find(sql) is var (offset, command)
            ? ExecutionUnit.CreateError(sql, offset, null, $"'{command}' is a command of another tool. {NothingExecuted}")
            : null;
    }

    private static async Task ExecuteUnitsAsync(IDatabaseSession session, IReadOnlyList<ExecutionUnit> units, bool continueOnError, ExecutionWriter writer, CancellationToken cancellationToken)
    {
        for (var i = 0; i < units.Count; i++)
        {
            try
            {
                await session.ExecuteAsync(units[i], writer, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                writer.Write(units[i].CreateError(null, GetMessage(ex)));
            }

            if (writer.HasErrors && !continueOnError)
            {
                WriteSkipped(writer, units.Count - i - 1);
                return;
            }
        }
    }

    private static void WriteSkipped(ExecutionWriter writer, int count)
    {
        if (count > 0)
        {
            writer.Write(new MessageEvent(MessageSeverity.Warning, count == 1 ? "1 statement was not executed." : $"{count} statements were not executed."));
        }
    }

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
}
