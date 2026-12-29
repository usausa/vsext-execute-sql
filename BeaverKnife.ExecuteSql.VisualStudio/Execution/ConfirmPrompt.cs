namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.VisualStudio.Resources;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Shell;

internal static class ConfirmPrompt
{
    public static Task<bool> AskAsync(IClientContext context, ConfirmEvent value, string connection, CancellationToken cancellationToken) =>
        context.Extensibility.Shell().ShowPromptAsync(CreateMessage(value, connection), CreateOptions(), cancellationToken);

    internal static string CreateMessage(ConfirmEvent value, string connection)
    {
        var lines = new[] { value.Text, $"{value.Target} will be executed on '{connection}'.", value.Reason.GetDescription() };
        return String.Join(Environment.NewLine, lines.Where(static x => x is not null));
    }

    internal static PromptOptions<bool> CreateOptions()
    {
        var options = new PromptOptions<bool>
        {
            Title = Strings.ConfirmTitle,
            Icon = ImageMoniker.KnownValues.StatusWarning
        };
        options.Choices.Add(Strings.ConfirmChoice, true);
        return options.WithCancel(false, true);
    }
}
