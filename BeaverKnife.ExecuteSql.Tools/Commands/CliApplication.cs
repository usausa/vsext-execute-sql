namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using System.Data.Common;
using System.Globalization;
using System.Reflection;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Tools.Execution;
using BeaverKnife.ExecuteSql.Tools.Output;

public sealed class CliApplication
{
    private readonly CliEnvironment environment;

    private readonly RootCommand rootCommand;

    private readonly Argument<string> fileArgument = new("file")
    {
        Description = $"SQL file. Use '{RunHandler.StandardInput}' to read from stdin."
    };

    private readonly Option<string?> connectionOption = new("--connection")
    {
        Description = "Connection name in the configuration file.",
        HelpName = "name"
    };

    private readonly Option<string?> connectionStringOption = new("--connection-string")
    {
        Description = "Connection string to use instead of the configuration file. Write a password as '${env:NAME}'.",
        HelpName = "value"
    };

    private readonly Option<string> formatOption = new("--format")
    {
        Description = "Output format.",
        DefaultValueFactory = static _ => OutputFormats.Table
    };

    private readonly Option<int> maxRowsOption = new("--max-rows")
    {
        Description = "Maximum number of rows to output for each result. 0 means no limit.",
        HelpName = "count",
        CustomParser = ParseMaxRows,
        DefaultValueFactory = static _ => 0
    };

    private readonly Option<PlanMode> planOption = new("--plan")
    {
        Description = "Show execution plans. 'estimated' does not execute the SQL, 'actual' executes it."
    };

    private readonly Option<bool> continueOnErrorOption = new("--continue-on-error")
    {
        Description = "Execute the remaining statements after an error."
    };

    private readonly Option<bool> yesOption = new("--yes")
    {
        Description = "Execute without confirmation, even if the connection has 'confirm' in the configuration file."
    };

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
            rootCommand.Add(CreateRunCommand(engine));
            rootCommand.Add(CreateRequestCommand(engine));
        }
    }

    public static string ToolVersion { get; } = GetToolVersion();

    public async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var parseResult = rootCommand.Parse(args);
        if (parseResult.Errors.Count > 0)
        {
            return WriteArgumentErrors(parseResult, args);
        }

        var output = OutputWriter.Create(environment.OpenOutput());
        await using var outputScope = output.ConfigureAwait(false);
        var configuration = new InvocationConfiguration
        {
            Output = output,
            EnableDefaultExceptionHandler = false,
            ProcessTerminationTimeout = null
        };
        try
        {
            return await parseResult.InvokeAsync(configuration, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return ExitCodes.Canceled;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var error = OutputWriter.Create(environment.OpenError());
            await using var errorScope = error.ConfigureAwait(false);
            new MessageWriter(error, string.Empty).Write(new ErrorEvent(null, ex.Message));
            return ExitCodes.Error;
        }
    }

    private int WriteArgumentErrors(ParseResult parseResult, string[] args)
    {
        var format = parseResult.GetResult(formatOption)?.Tokens is [{ Value: var value }] ? value : OutputFormats.Table;
        using var error = OutputWriter.Create(environment.OpenError());
        using var output = OutputFactory.Create(format, environment.OpenOutput(), new MessageWriter(error, string.Empty));
        output.WriteFailure(FindArgumentErrors(parseResult, args).Select(static x => new ErrorEvent(null, x)));
        return ExitCodes.Error;
    }

    private IEnumerable<string> FindArgumentErrors(ParseResult parseResult, string[] args)
    {
        var count = 0;
        for (var i = 0; i < args.Length; i++)
        {
            var current = rootCommand.Parse(args[..(i + 1)]).UnmatchedTokens.Count;
            if (current > count)
            {
                yield return args[i] is ['-', _, ..] ? CreateOptionError(args[i]) : $"Argument {i + 1} is not recognized.";
            }

            count = current;
        }

        foreach (var error in parseResult.Errors.Where(x => !parseResult.UnmatchedTokens.Any(token => x.Message.Contains($"'{token}'", StringComparison.Ordinal))))
        {
            yield return error.Message;
        }
    }

    private static string CreateOptionError(string value) => $"Unrecognized option '{value.Split('=', ':')[0]}'.";

    private static string GetToolVersion()
    {
        var version = typeof(CliApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var index = version.IndexOf('+', StringComparison.Ordinal);
        return index < 0 ? version : version[..index];
    }

    private Command CreateRunCommand(IDatabaseEngine engine)
    {
        fileArgument.Validators.Add(ValidateFile);
        connectionStringOption.Validators.Add(ValidateConnectionString);
        formatOption.AcceptOnlyFromAmong(OutputFormats.All);
        planOption.AcceptOnlyFromAmong("estimated", "actual");
        var command = new Command("run", "Execute a SQL file.")
        {
            fileArgument,
            connectionOption,
            connectionStringOption,
            formatOption,
            maxRowsOption,
            planOption,
            continueOnErrorOption,
            yesOption
        };
        command.Validators.Add(ValidateConnection);
        command.Validators.Add(ValidatePlan);
        command.SetAction((parseResult, token) => new RunHandler(engine, environment).RunAsync(CreateRunOptions(parseResult), token));
        return command;
    }

    private static void ValidateFile(ArgumentResult result)
    {
        if ((result.Tokens is [{ Value: { Length: > 1 } value }]) && value.StartsWith('-'))
        {
            result.AddError(CreateOptionError(value));
        }
    }

    private static void ValidateConnectionString(OptionResult result)
    {
        try
        {
            _ = new DbConnectionStringBuilder { ConnectionString = result.GetValueOrDefault<string>() };
        }
        catch (ArgumentException ex)
        {
            result.AddError($"Invalid value for '--connection-string'. {ex.Message}");
        }
    }

    private static int ParseMaxRows(ArgumentResult result)
    {
        if (!Int32.TryParse(result.Tokens[0].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            result.AddError($"Invalid value for '--max-rows'. Use an integer from 0 to {Int32.MaxValue}.");
        }

        return value;
    }

    private void ValidateConnection(CommandResult result)
    {
        if ((result.GetResult(connectionOption) is not null) && (result.GetResult(connectionStringOption) is not null))
        {
            result.AddError("'--connection' cannot be used with '--connection-string'.");
        }
    }

    private void ValidatePlan(CommandResult result)
    {
        if ((result.GetResult(planOption) is not null) && (result.GetResult(formatOption)?.Tokens is [{ Value: OutputFormats.Csv or OutputFormats.Tsv }]))
        {
            result.AddError($"'{planOption.Name}' cannot be used with '{formatOption.Name} {result.GetValue(formatOption)}'.");
        }
    }

    private RunOptions CreateRunOptions(ParseResult parseResult) => new(parseResult.GetRequiredValue(fileArgument), parseResult.GetRequiredValue(formatOption))
    {
        Connection = parseResult.GetValue(connectionOption),
        ConnectionString = parseResult.GetValue(connectionStringOption),
        MaxRows = parseResult.GetValue(maxRowsOption),
        Plan = parseResult.GetValue(planOption),
        ContinueOnError = parseResult.GetValue(continueOnErrorOption),
        IsConfirmed = parseResult.GetValue(yesOption)
    };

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
