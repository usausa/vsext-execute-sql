namespace BeaverKnife.ExecuteSql.VisualStudio;

using BeaverKnife.ExecuteSql.VisualStudio.Connections;
using BeaverKnife.ExecuteSql.VisualStudio.Documents;
using BeaverKnife.ExecuteSql.VisualStudio.Execution;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;

[VisualStudioContribution]
public sealed class ExtensionEntrypoint : Extension
{
    public override ExtensionConfiguration ExtensionConfiguration => new()
    {
        Metadata = new(
            id: "BeaverKnife.ExecuteSql",
            version: ExtensionAssemblyVersion,
            publisherName: "machi_pon",
            displayName: "Execute SQL for Visual Studio",
            description: "Execute SQL files with Alt+Q, and show the results and the execution plans. For Visual Studio 2026.")
        {
            MoreInfo = "https://github.com/usausa/vsext-execute-sql",
            License = "LICENSE.txt",
            Icon = "Icon.png",
            Tags = ["sql", "database", "query", "execution-plan", "sqlserver", "postgresql", "mysql", "sqlite"],
            InstallationTargetVersion = "[18.12,)",
            InstallationTargetArchitecture = VisualStudioArchitecture.Amd64 | VisualStudioArchitecture.Arm64,
            Preview = false
        },
        LoadedWhen = DocumentConstraints.ActiveSql
    };

    protected override void InitializeServices(IServiceCollection serviceCollection)
    {
        base.InitializeServices(serviceCollection);
        serviceCollection.AddSingleton<IDocumentService, DocumentService>();
        serviceCollection.AddSingleton<OpenDocuments>();
        serviceCollection.AddSingleton<DocumentEventsListener>();
        serviceCollection.AddSingleton<ISolutionService, SolutionService>();
        serviceCollection.AddSingleton<ConfigurationLocator>();
        serviceCollection.AddSingleton<ConnectionList>();
        serviceCollection.AddSingleton<SqlExecutor>();
    }

    protected override async Task OnInitializedAsync(VisualStudioExtensibility extensibility, CancellationToken cancellationToken)
    {
        await base.OnInitializedAsync(extensibility, cancellationToken).ConfigureAwait(false);
        var listener = ServiceProvider.GetRequiredService<DocumentEventsListener>();
        await extensibility.Documents().SubscribeAsync(listener, @"(?i)\.sql(\?|$)", CancellationToken.None).ConfigureAwait(false);
    }
}
