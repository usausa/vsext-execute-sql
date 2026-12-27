namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using BeaverKnife.ExecuteSql.VisualStudio.Execution;
using BeaverKnife.ExecuteSql.VisualStudio.Resources;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.ToolWindows;
using Microsoft.VisualStudio.RpcContracts.RemoteUI;

[VisualStudioContribution]
internal sealed class ResultWindow : ToolWindow
{
    private const string OutputWindow = "34e76e81-ee4a-11d0-ae2e-00a0c90fffc3";

    private readonly SqlExecutor executor;

    public ResultWindow(VisualStudioExtensibility extensibility, SqlExecutor executor)
        : base(extensibility)
    {
        this.executor = executor;
        Title = Strings.ResultWindowTitle;
    }

    public override ToolWindowConfiguration ToolWindowConfiguration => new()
    {
        Placement = ToolWindowPlacement.DockedTo(new Guid(OutputWindow)),
        DockDirection = Dock.Bottom
    };

    public override Task<IRemoteUserControl> GetContentAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IRemoteUserControl>(new ResultControl(executor.Model));
}
