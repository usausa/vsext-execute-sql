namespace BeaverKnife.ExecuteSql.Tools.Commands;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class ConfirmPrompt
{
    private readonly CliEnvironment environment;

    private readonly TextWriter writer;

    private readonly string connectionName;

    public ConfirmPrompt(CliEnvironment environment, TextWriter writer, string connectionName)
    {
        this.environment = environment;
        this.writer = writer;
        this.connectionName = connectionName;
    }

    public async Task<bool> AskAsync(ConfirmEvent value, CancellationToken cancellationToken)
    {
        if (!environment.IsTerminal)
        {
            throw new NotSupportedException(value.Reason == ConfirmReason.PlanRefused
                ? $"{value.Text} Remove '--plan' to execute without the execution plan. Nothing was changed."
                : $"{value.Target} on '{connectionName}' must be confirmed, but there is no terminal. Use '--yes' to execute without confirmation. Nothing was changed.");
        }

        if (value.Text is not null)
        {
            await writer.WriteLineAsync(value.Text).ConfigureAwait(false);
        }

        await writer.WriteLineAsync($"{value.Target} will be executed on '{connectionName}' ({FormatTarget(value)}).").ConfigureAwait(false);
        if (value.Reason.GetDescription() is { } description)
        {
            await writer.WriteLineAsync(description).ConfigureAwait(false);
        }

        return await ReadAnswerAsync(new InputLineReader(environment.OpenInput()), cancellationToken).ConfigureAwait(false);
    }

    private static string FormatTarget(ConfirmEvent value) => value.Database is null ? value.DataSource : $"{value.DataSource}, {value.Database}";

    private async Task<bool> ReadAnswerAsync(InputLineReader input, CancellationToken cancellationToken)
    {
        while (true)
        {
            await writer.WriteAsync("Are you sure? (y/n) ").ConfigureAwait(false);
            await writer.FlushAsync(CancellationToken.None).ConfigureAwait(false);
            switch (await ReadLineAsync(input, cancellationToken).ConfigureAwait(false))
            {
                case "Y" or "YES":
                    return true;
                case "N" or "NO" or null:
                    return false;
            }
        }
    }

    private async Task<string?> ReadLineAsync(InputLineReader input, CancellationToken cancellationToken)
    {
        string? line = null;
        try
        {
            line = await input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (line is null)
            {
                await writer.WriteLineAsync().ConfigureAwait(false);
            }
        }

        return line?.Trim().ToUpperInvariant();
    }
}
