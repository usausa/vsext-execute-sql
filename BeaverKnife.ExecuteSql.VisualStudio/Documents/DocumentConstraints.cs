namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;

internal static class DocumentConstraints
{
    public static ActivationConstraint ActiveSql => ActivationConstraint.Or(
        ActivationConstraint.EditorContentType("SQL Server Tools"),
        ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"(?i)\.sql$"));
}
