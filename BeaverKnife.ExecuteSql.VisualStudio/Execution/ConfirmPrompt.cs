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
        var text = $"{String.Join(", ", value.Statements)} will be executed on '{connection}'.";
        return value.Reason == ConfirmReason.WithoutWhere ? $"{text}{Environment.NewLine}There is an UPDATE or DELETE without WHERE." : text;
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
