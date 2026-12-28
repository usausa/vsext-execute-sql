namespace BeaverKnife.ExecuteSql.VisualStudio.Commands;

using BeaverKnife.ExecuteSql.VisualStudio.Execution;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
internal sealed class CancelCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.ExecuteSql.VisualStudio.Commands.CancelCommand.DisplayName%";

    private readonly SqlExecutor executor;

    public CancelCommand(VisualStudioExtensibility extensibility, SqlExecutor executor)
        : base(extensibility)
    {
        this.executor = executor;
    }

    public override CommandConfiguration CommandConfiguration { get; } = new(DisplayNameKey)
    {
        Icon = new CommandIconConfiguration(ImageMoniker.KnownValues.Stop, IconSettings.IconAndText)
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        executor.Cancel();
        return Task.CompletedTask;
    }
}
