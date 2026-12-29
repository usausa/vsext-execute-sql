namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

using BeaverKnife.ExecuteSql.VisualStudio.Resources;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Shell;

internal static class OverwritePrompt
{
    public static Task<bool> AskAsync(IClientContext context, string path, CancellationToken cancellationToken) =>
        context.Extensibility.Shell().ShowPromptAsync(CreateMessage(path), CreateOptions(), cancellationToken);

    internal static string CreateMessage(string path) => $"'{Path.GetFileName(path)}' already exists. Do you want to replace it?";

    internal static PromptOptions<bool> CreateOptions()
    {
        var options = new PromptOptions<bool>
        {
            Title = Strings.SavePlanTitle,
            Icon = ImageMoniker.KnownValues.StatusWarning
        };
        options.Choices.Add(Strings.OverwriteChoice, true);
        return options.WithCancel(false, true);
    }
}
