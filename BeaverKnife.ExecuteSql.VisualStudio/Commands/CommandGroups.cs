namespace BeaverKnife.ExecuteSql.VisualStudio.Commands;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

internal static class CommandGroups
{
    private const string ExecutionMenuKey = "%BeaverKnife.ExecuteSql.VisualStudio.Commands.CommandGroups.ExecutionMenu.DisplayName%";

    private const string ShellMainMenu = "d309f791-903f-11d0-9efc-00a0c911004f";

    private const uint EditorContextMenuId = 0x040D;

    private const ushort TopPriority = 0x0001;

    [VisualStudioContribution]
    internal static MenuConfiguration ExecutionMenu { get; } = new(ExecutionMenuKey)
    {
        Placements = [CommandPlacement.KnownPlacements.ToolsMenu],
        Children = [MenuChild.Command<ExecuteCommand>(), MenuChild.Command<ShowEstimatedPlanCommand>(), MenuChild.Command<ExecuteWithActualPlanCommand>(), MenuChild.Command<CancelCommand>(), MenuChild.Separator, MenuChild.Command<ChangeConnectionCommand>()]
    };

    [VisualStudioContribution]
    internal static CommandGroupConfiguration EditorContextMenu { get; } = new(GroupPlacement.VsctParent(new Guid(ShellMainMenu), EditorContextMenuId, TopPriority))
    {
        Children = [GroupChild.Command<ExecuteCommand>(), GroupChild.Command<ShowEstimatedPlanCommand>(), GroupChild.Command<ExecuteWithActualPlanCommand>()]
    };
}
