namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;

internal sealed class FakeDocumentService : IDocumentService
{
    private readonly Dictionary<string, SortedDictionary<int, string>> copies = new(StringComparer.Ordinal);

    public int Version { get; private set; } = 1;

    public string Text { get; private set; } = string.Empty;

    public bool IsOpen { get; set; } = true;

    public Queue<string> EditsBeforeCopy { get; } = [];

    public Queue<string> EditsAfterCopy { get; } = [];

    public int CopyCount => copies.Count;

    public void Edit(string text)
    {
        Change(text);
        foreach (var copy in copies.Values)
        {
            copy[Version] = copy.Values.Last() + text;
        }
    }

    public Task<int?> FindVersionAsync(string path) => Task.FromResult<int?>(IsOpen ? Version : null);

    public Task<DocumentText?> RequestAsync(string path, int version)
    {
        if (!copies.TryGetValue(path, out var copy))
        {
            if (EditsBeforeCopy.TryDequeue(out var before))
            {
                Edit(before);
            }

            copy = new SortedDictionary<int, string> { [Version] = Text };
            copies[path] = copy;
            if (EditsAfterCopy.TryDequeue(out var after))
            {
                Change(after);
            }
        }

        if (copy.TryGetValue(version, out var text))
        {
            return Task.FromResult<DocumentText?>(new DocumentText(path, text, [0, .. text.Index().Where(static x => x.Item == '\n').Select(static x => x.Index + 1)]));
        }

        return version > copy.Keys.Last()
            ? new TaskCompletionSource<DocumentText?>().Task
            : Task.FromException<DocumentText?>(new SnapshotVersionNotAvailableException());
    }

    private void Change(string text)
    {
        Text += text;
        Version++;
    }
}
