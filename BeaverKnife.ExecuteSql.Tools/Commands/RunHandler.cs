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
        var error = OutputWriter.Create(environment.OpenError());
        await using var errorScope = error.ConfigureAwait(false);
        var messages = new MessageWriter(error, options.File == StandardInput ? StandardInputName : options.File);
        using var output = OutputFactory.Create(options.Format, environment.OpenOutput(), messages);
        var errors = new List<string>();
        var path = options.File == StandardInput ? null : Path.GetFullPath(options.File, environment.CurrentDirectory);
        if ((ReadSql(path, input, errors) is not { } sql) || (FindTarget(options, path, errors) is not { } target))
        {
            output.WriteFailure(errors.Select(static x => new ErrorEvent(null, x)));
            return ExitCodes.Error;
        }

        var prompt = new ConfirmPrompt(environment, error, target.Name);
        var runner = new ExecutionRunner(engine, CliApplication.ToolVersion, environment.ChangeDirectory, prompt.AskAsync);
        return ExitCodes.FromOutcome(await runner.RunAsync(CreateRequest(options, target, sql), output, cancellationToken).ConfigureAwait(false));
    }

    private async Task<byte[]> ReadInputAsync(CancellationToken cancellationToken)
    {
        var input = environment.OpenInput();
        await using var inputScope = input.ConfigureAwait(false);
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
        return buffer.ToArray();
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

    private ConnectionTarget? FindTarget(RunOptions options, string? path, List<string> errors)
    {
        var finder = new ConnectionFinder(engine.Provider, errors);
        return options.ConnectionString is { } connectionString
            ? finder.CreateTarget(connectionString, environment.CurrentDirectory, 0)
            : finder.Find(Path.GetDirectoryName(path) ?? environment.CurrentDirectory, options.Connection);
    }

    private static ExecuteRequest CreateRequest(RunOptions options, ConnectionTarget target, string sql) => new()
    {
        Id = 1,
        ConnectionString = target.ConnectionString,
        BaseDirectory = target.BaseDirectory,
        Sql = sql,
        MaxRows = options.MaxRows,
        MaxCellLength = 0,
        CommandTimeout = target.CommandTimeout,
        Plan = PlanMode.None,
        Confirm = options.IsConfirmed ? ConfirmMode.Never : target.Confirm,
        ContinueOnError = options.ContinueOnError
    };
}
