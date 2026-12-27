namespace BeaverKnife.ExecuteSql.VisualStudio.Commands;

using BeaverKnife.ExecuteSql.VisualStudio.Execution;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
internal sealed class ShowResultsCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.ExecuteSql.VisualStudio.Commands.ShowResultsCommand.DisplayName%";

    public ShowResultsCommand(VisualStudioExtensibility extensibility)
        : base(extensibility)
    {
    }

    public override CommandConfiguration CommandConfiguration { get; } = new(DisplayNameKey)
    {
        Placements = [CommandPlacement.KnownPlacements.ViewOtherWindowsMenu]
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken) =>
        SqlExecutor.ShowWindowAsync(context, true, cancellationToken);
}
