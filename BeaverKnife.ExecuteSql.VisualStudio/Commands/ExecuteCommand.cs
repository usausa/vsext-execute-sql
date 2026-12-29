namespace BeaverKnife.ExecuteSql.VisualStudio.Commands;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
internal sealed class ExecuteCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.ExecuteSql.VisualStudio.Commands.ExecuteCommand.DisplayName%";

    private readonly SqlExecutor executor;

    public ExecuteCommand(VisualStudioExtensibility extensibility, SqlExecutor executor)
        : base(extensibility)
    {
        this.executor = executor;
    }

    public override CommandConfiguration CommandConfiguration { get; } = new(DisplayNameKey)
    {
        Icon = new CommandIconConfiguration(ImageMoniker.KnownValues.Run, IconSettings.IconAndText),
        Shortcuts = [new CommandShortcutConfiguration(ModifierKey.LeftAlt, Key.Q)],
        EnabledWhen = DocumentConstraints.ActiveSql
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        executor.Start(context, true, PlanMode.None);
        return Task.CompletedTask;
    }
}
