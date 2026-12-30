namespace BeaverKnife.ExecuteSql.VisualStudio.Commands;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
internal sealed class ExecuteWithActualPlanCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.ExecuteSql.VisualStudio.Commands.ExecuteWithActualPlanCommand.DisplayName%";

    private readonly SqlExecutor executor;

    public ExecuteWithActualPlanCommand(VisualStudioExtensibility extensibility, SqlExecutor executor)
        : base(extensibility)
    {
        this.executor = executor;
    }

    public override CommandConfiguration CommandConfiguration { get; } = new(DisplayNameKey)
    {
        Icon = new CommandIconConfiguration(ImageMoniker.KnownValues.RunQuery, IconSettings.IconAndText),
        Shortcuts = [new CommandShortcutConfiguration(ModifierKey.ShiftLeftAlt, Key.X)],
        EnabledWhen = DocumentConstraints.ActiveSql
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        executor.Start(context, true, PlanMode.Actual);
        return Task.CompletedTask;
    }
}
