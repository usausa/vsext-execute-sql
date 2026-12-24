namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.CommandLine;

public sealed class CliApplication
{
    private readonly TextWriter output;

    private readonly TextWriter error;

    private readonly RootCommand rootCommand;

    public CliApplication(string description, TextWriter output, TextWriter error)
    {
        this.output = output;
        this.error = error;
        rootCommand = new RootCommand(description);
    }

    public Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var configuration = new InvocationConfiguration
        {
            Output = output,
            Error = error
        };
        return rootCommand.Parse(args).InvokeAsync(configuration, cancellationToken);
    }
}
