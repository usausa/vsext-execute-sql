namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.CommandLine;
using System.CommandLine.Invocation;
using System.Reflection;

using BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class CliApplication
{
    private readonly CliEnvironment environment;

    private readonly RootCommand rootCommand;

    public CliApplication(string description, IDatabaseEngine? engine, CliEnvironment environment)
    {
        this.environment = environment;
        rootCommand = new RootCommand(description);
        foreach (var option in rootCommand.Options.OfType<VersionOption>())
        {
            option.Action = new VersionAction();
        }

        if (engine is not null)
        {
            rootCommand.Add(CreateRequestCommand(engine));
        }
    }

    public static string ToolVersion { get; } = GetToolVersion();

    public Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var configuration = new InvocationConfiguration
        {
            Output = environment.Output,
            Error = environment.Error
        };
        return rootCommand.Parse(args).InvokeAsync(configuration, cancellationToken);
    }

    private static string GetToolVersion()
    {
        var version = typeof(CliApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var index = version.IndexOf('+', StringComparison.Ordinal);
        return index < 0 ? version : version[..index];
    }

    private Command CreateRequestCommand(IDatabaseEngine engine)
    {
        var command = new Command("request", "Execute a JSON request from stdin and write JSON events to stdout. Used by editors.");
        command.SetAction((_, token) => new RequestHandler(engine, environment).RunAsync(token));
        return command;
    }

    private sealed class VersionAction : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            parseResult.InvocationConfiguration.Output.WriteLine(ToolVersion);
            return ExitCodes.Success;
        }
    }
}
