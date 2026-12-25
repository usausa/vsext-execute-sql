namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;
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
        using var reader = new StreamReader(environment.OpenInput(), Encoding.UTF8);
        var stream = environment.OpenOutput();
        await using var streamScope = stream.ConfigureAwait(false);
        var output = new NdjsonOutput(stream);
        var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        ExecuteRequest request;
        try
        {
            request = RequestReader.ReadRequest(line ?? string.Empty);
        }
        catch (JsonException ex)
        {
            output.Write(new ErrorEvent(ErrorEvent.ProtocolCode, ex.Message) { Protocol = ProtocolVersion.Current });
            output.Write(new EndEvent(ExecutionStatus.Error, 0));
            return ExitCodes.Error;
        }

        var runner = new ExecutionRunner(engine, CliApplication.ToolVersion, environment.ChangeDirectory);
        return ExitCodes.FromOutcome(await runner.RunAsync(request, output, cancellationToken).ConfigureAwait(false));
    }
}
