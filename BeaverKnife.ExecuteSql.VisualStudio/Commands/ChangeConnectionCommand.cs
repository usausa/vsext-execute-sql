namespace BeaverKnife.ExecuteSql.VisualStudio.Commands;

using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
internal sealed class ChangeConnectionCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.ExecuteSql.VisualStudio.Commands.ChangeConnectionCommand.DisplayName%";

    private readonly SqlExecutor executor;

    public ChangeConnectionCommand(VisualStudioExtensibility extensibility, SqlExecutor executor)
        : base(extensibility)
    {
        this.executor = executor;
    }

    public override CommandConfiguration CommandConfiguration { get; } = new(DisplayNameKey)
    {
        EnabledWhen = DocumentConstraints.ActiveSql
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken) =>
        executor.ChangeConnectionAsync(context, cancellationToken);
}
