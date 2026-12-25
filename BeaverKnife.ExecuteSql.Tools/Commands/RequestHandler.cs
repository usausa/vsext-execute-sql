namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;
using BeaverKnife.ExecuteSql.Tools.Output;

internal sealed class RequestHandler
{
    private readonly IDatabaseEngine engine;

    private readonly CliEnvironment environment;

    public RequestHandler(IDatabaseEngine engine, CliEnvironment environment)
    {
        this.engine = engine;
        this.environment = environment;
    }

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var input = new InputLineReader(environment.OpenInput());
        var line = await input.ReadLineAsync(cancellationToken).ConfigureAwait(false) ?? string.Empty;
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var execution = Task.Run(() => ExecuteAsync(line, source.Token), CancellationToken.None);
        if (await Task.WhenAny(execution, input.Completion).ConfigureAwait(false) != execution)
        {
            await source.CancelAsync().ConfigureAwait(false);
        }

        return await execution.ConfigureAwait(false);
    }

    private async Task<int> ExecuteAsync(string line, CancellationToken cancellationToken)
    {
        using var output = new NdjsonOutput(environment.OpenOutput());
        ExecuteRequest request;
        try
        {
            request = RequestReader.ReadRequest(line);
        }
        catch (JsonException ex)
        {
            output.WriteFailure([new ErrorEvent(ErrorEvent.ProtocolCode, ex.Message) { Protocol = ProtocolVersion.Current }]);
            return ExitCodes.Error;
        }

        var runner = new ExecutionRunner(engine, CliApplication.ToolVersion, environment.ChangeDirectory);
        return ExitCodes.FromOutcome(await runner.RunAsync(request, output, cancellationToken).ConfigureAwait(false));
    }
}
