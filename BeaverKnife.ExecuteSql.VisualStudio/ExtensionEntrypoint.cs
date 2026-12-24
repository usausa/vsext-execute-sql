namespace BeaverKnife.ExecuteSql.VisualStudio;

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
            description: "Execute SQL files in Visual Studio 2026.")
        {
            MoreInfo = "https://github.com/usausa/vsext-execute-sql",
            License = "LICENSE.txt",
            Tags = ["sql"],
            InstallationTargetVersion = "[18.12,)",
            InstallationTargetArchitecture = VisualStudioArchitecture.Amd64 | VisualStudioArchitecture.Arm64,
            Preview = false
        }
    };
}
