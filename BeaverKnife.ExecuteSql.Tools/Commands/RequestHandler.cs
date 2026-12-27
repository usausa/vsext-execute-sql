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
        var token = source.Token;
        var execution = Task.Run(() => ExecuteAsync(line, input, token), CancellationToken.None);
        if (await Task.WhenAny(execution, input.Completion).ConfigureAwait(false) != execution)
        {
            await source.CancelAsync().ConfigureAwait(false);
        }

        return await execution.ConfigureAwait(false);
    }

    private async Task<int> ExecuteAsync(string line, InputLineReader input, CancellationToken cancellationToken)
    {
        using var output = new NdjsonOutput(environment.OpenOutput());
        return await ExecuteAsync(line, input, output, cancellationToken).ConfigureAwait(false);
    }

    private async Task<int> ExecuteAsync(string line, InputLineReader input, NdjsonOutput output, CancellationToken cancellationToken)
    {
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

        var runner = new ExecutionRunner(engine, CliApplication.ToolVersion, environment.ChangeDirectory, ConfirmAsync);
        return ExitCodes.FromOutcome(await runner.RunAsync(request, output, cancellationToken).ConfigureAwait(false));

        Task<bool> ConfirmAsync(ConfirmEvent value, CancellationToken token)
        {
            output.Write(value);
            return ReadAnswerAsync(value.Id, input, token);
        }
    }

    private static async Task<bool> ReadAnswerAsync(int id, InputLineReader input, CancellationToken cancellationToken)
    {
        if (await input.ReadLineAsync(cancellationToken).ConfigureAwait(false) is not { } line)
        {
            return false;
        }

        var answer = RequestReader.ReadAnswer(line);
        return answer.Id == id ? answer.Confirm : throw new JsonException("Invalid value for 'id'.");
    }
}
