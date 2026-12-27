namespace BeaverKnife.ExecuteSql.Tools;

using System.Text;

using BeaverKnife.ExecuteSql.Tools.Commands;
using BeaverKnife.ExecuteSql.Tools.Execution;

internal sealed class CliClient
{
    public string CurrentDirectory { get; init; } = AppContext.BaseDirectory;

    public byte[] Input { get; init; } = [];

    public Func<Stream>? OpenInput { get; init; }

    public Func<MemoryStream> CreateOutput { get; init; } = static () => new MemoryStream();

    public Action<string> ChangeDirectory { get; init; } = static _ => { };

    public bool IsTerminal { get; init; }

    public CancellationToken CancellationToken { get; init; } = TestContext.Current.CancellationToken;

    public async Task<CliResult> RunAsync(IDatabaseEngine? engine, params string[] args)
    {
        var outputs = new List<MemoryStream>();
        var errors = new List<MemoryStream>();
        var environment = new CliEnvironment(CurrentDirectory, OpenInput ?? (() => new MemoryStream(Input)), () => Add(outputs, CreateOutput()), () => Add(errors, new MemoryStream()), ChangeDirectory, IsTerminal);
        var exitCode = await new CliApplication("Test.", engine, environment).RunAsync(args, CancellationToken).ConfigureAwait(true);
        return new CliResult(exitCode, GetText(outputs), GetText(errors));
    }

    private static MemoryStream Add(List<MemoryStream> streams, MemoryStream stream)
    {
        streams.Add(stream);
        return stream;
    }

    private static string GetText(IEnumerable<MemoryStream> streams) => String.Concat(streams.Select(static x => Encoding.UTF8.GetString(x.ToArray())));
}
