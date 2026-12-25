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
        using var output = new NdjsonOutput(environment.OpenOutput());
        var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        ExecuteRequest request;
        try
        {
            request = RequestReader.ReadRequest(line ?? string.Empty);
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
