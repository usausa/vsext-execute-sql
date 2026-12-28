namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using Microsoft.VisualStudio.Extensibility.UI;

internal sealed class ConnectionControl : RemoteUserControl
{
    private static readonly int[] FocusDelays = [0, 150, 350];

    private readonly ConnectionDialogModel model;

    public ConnectionControl(ConnectionDialogModel model)
        : base(model)
    {
        this.model = model;
    }

    public bool IsLoaded { get; private set; }

    public override async Task ControlLoadedAsync(CancellationToken cancellationToken)
    {
        IsLoaded = true;
        await base.ControlLoadedAsync(cancellationToken).ConfigureAwait(false);
        _ = FocusAsync();
    }

    private async Task FocusAsync()
    {
        var index = model.SelectedIndex;
        foreach (var delay in FocusDelays)
        {
            await Task.Delay(delay).ConfigureAwait(false);
            if (model.SelectedIndex != index)
            {
                return;
            }

            model.IsActive = false;
            model.IsActive = true;
        }
    }
}
