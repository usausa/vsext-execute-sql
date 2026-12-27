namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;
using BeaverKnife.ExecuteSql.Tools.Output;

internal sealed class RunHandler
{
    public const string StandardInput = "-";

    private const string StandardInputName = "<stdin>";

    private readonly IDatabaseEngine engine;

    private readonly CliEnvironment environment;

    public RunHandler(IDatabaseEngine engine, CliEnvironment environment)
    {
        this.engine = engine;
        this.environment = environment;
    }

    public async Task<int> RunAsync(RunOptions options, CancellationToken cancellationToken)
    {
        var input = options.File == StandardInput ? await ReadInputAsync(cancellationToken).ConfigureAwait(false) : [];
        using var error = OutputWriter.Create(environment.OpenError());
        var messages = new MessageWriter(error, options.File == StandardInput ? StandardInputName : options.File);
        using var output = OutputFactory.Create(options.Format, environment.OpenOutput(), messages);
        var errors = new List<string>();
        if (CreateRequest(options, input, errors) is not { } request)
        {
            output.WriteFailure(errors.Select(static x => new ErrorEvent(null, x)));
            return ExitCodes.Error;
        }

        var runner = new ExecutionRunner(engine, CliApplication.ToolVersion, environment.ChangeDirectory);
        return ExitCodes.FromOutcome(await runner.RunAsync(request, output, cancellationToken).ConfigureAwait(false));
    }

    private async Task<byte[]> ReadInputAsync(CancellationToken cancellationToken)
    {
        using var input = environment.OpenInput();
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
        return buffer.ToArray();
    }

    private ExecuteRequest? CreateRequest(RunOptions options, byte[] input, List<string> errors)
    {
        var path = options.File == StandardInput ? null : Path.GetFullPath(options.File, environment.CurrentDirectory);
        if (ReadSql(path, input, errors) is not { } sql)
        {
            return null;
        }

        var finder = new ConnectionFinder(engine.Provider, errors);
        var target = options.ConnectionString is { } connectionString
            ? finder.CreateTarget(connectionString, environment.CurrentDirectory, 0)
            : finder.Find(Path.GetDirectoryName(path) ?? environment.CurrentDirectory, options.Connection);
        if (target is null)
        {
            return null;
        }

        return new ExecuteRequest
        {
            Id = 1,
            ConnectionString = target.ConnectionString,
            BaseDirectory = target.BaseDirectory,
            Sql = sql,
            MaxRows = options.MaxRows,
            MaxCellLength = 0,
            CommandTimeout = target.CommandTimeout,
            Plan = PlanMode.None,
            Confirm = ConfirmMode.Never,
            ContinueOnError = options.ContinueOnError
        };
    }

    private static string? ReadSql(string? path, byte[] input, List<string> errors)
    {
        try
        {
            return SqlDecoder.Decode(path is null ? input : File.ReadAllBytes(path));
        }
        catch (DecoderFallbackException)
        {
            errors.Add($"'{path ?? StandardInputName}' cannot be decoded. Use UTF-8, or UTF-16 with BOM.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add(ex.Message);
        }

        return null;
    }
}
