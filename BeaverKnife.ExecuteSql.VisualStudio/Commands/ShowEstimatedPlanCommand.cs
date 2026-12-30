namespace BeaverKnife.ExecuteSql.VisualStudio.Commands;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
internal sealed class ShowEstimatedPlanCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.ExecuteSql.VisualStudio.Commands.ShowEstimatedPlanCommand.DisplayName%";

    private readonly SqlExecutor executor;

    public ShowEstimatedPlanCommand(VisualStudioExtensibility extensibility, SqlExecutor executor)
        : base(extensibility)
    {
        this.executor = executor;
    }

    public override CommandConfiguration CommandConfiguration { get; } = new(DisplayNameKey)
    {
        Icon = new CommandIconConfiguration(ImageMoniker.KnownValues.ShowCallGraph, IconSettings.IconAndText),
        Shortcuts = [new CommandShortcutConfiguration(ModifierKey.LeftAlt, Key.X)],
        EnabledWhen = DocumentConstraints.ActiveSql
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        executor.Start(context, true, PlanMode.Estimated);
        return Task.CompletedTask;
    }
}
