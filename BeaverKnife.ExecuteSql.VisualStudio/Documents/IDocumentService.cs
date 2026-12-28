namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

internal interface IDocumentService
{
    Task<int?> FindVersionAsync(string path);

    Task<DocumentText?> RequestAsync(string path, int version);
}
