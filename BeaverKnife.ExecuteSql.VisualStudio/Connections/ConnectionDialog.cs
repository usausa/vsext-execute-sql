namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;
using BeaverKnife.ExecuteSql.VisualStudio.Resources;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.RpcContracts.Notifications;

internal static class ConnectionDialog
{
    public static async Task<ConnectionSettings?> ShowAsync(IClientContext context, ConnectionConfiguration configuration, CancellationToken cancellationToken)
    {
        var model = new ConnectionDialogModel(configuration);
        using var control = new ConnectionControl(model);
        var result = await context.Extensibility.Shell().ShowDialogAsync(control, Strings.ConnectionDialogTitle, DialogOption.OKCancel, cancellationToken).ConfigureAwait(false);
        return (result == DialogResult.OK) && control.IsLoaded ? configuration.Settings.Connections[model.SelectedIndex] : null;
    }
}
