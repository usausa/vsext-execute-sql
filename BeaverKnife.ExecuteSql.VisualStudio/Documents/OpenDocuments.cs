namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;

internal sealed class OpenDocuments
{
    private const int MaxCopies = 3;

    private static readonly TimeSpan ArrivalLimit = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan ResponseLimit = TimeSpan.FromMilliseconds(100);

    private readonly IDocumentService service;

    private readonly Lock sync = new();

    private readonly Dictionary<string, DocumentCopy> copies = new(StringComparer.OrdinalIgnoreCase);

    public OpenDocuments(IDocumentService service)
    {
        this.service = service;
    }

    public void Closed(string path)
    {
        lock (sync)
        {
            Replace(path);
        }
    }

    public async Task<bool> IsOpenAsync(string path) =>
        await service.FindVersionAsync(path).ConfigureAwait(false) is not null;

    public async Task<DocumentText?> ReadAsync(string path, int version, bool isExact)
    {
        int? target = version;
        for (var i = 0; (i < MaxCopies) && (target is { } requested); i++)
        {
            if (await ReadCopyAsync(path, requested).ConfigureAwait(false) is { } document)
            {
                return document;
            }

            target = isExact ? version : await service.FindVersionAsync(path).ConfigureAwait(false);
        }

        return null;
    }

    private async Task<DocumentText?> ReadCopyAsync(string path, int version)
    {
        var copy = GetCopy(path);
        var document = await ReceiveAsync(copy, version).ConfigureAwait(false);
        if ((document is null) || !String.Equals(document.Path, path, StringComparison.OrdinalIgnoreCase))
        {
            Discard(path, copy);
            return null;
        }

        if (copy.IsConfirmed)
        {
            return document;
        }

        if (await ReceiveAsync(copy, version - 1).ConfigureAwait(false) is not null)
        {
            Discard(path, copy);
            return null;
        }

        copy.IsConfirmed = await service.FindVersionAsync(path).ConfigureAwait(false) == version;
        if (!copy.IsConfirmed)
        {
            Discard(path, copy);
        }

        return document;
    }

    private async Task<DocumentText?> ReceiveAsync(DocumentCopy copy, int version)
    {
        var request = service.RequestAsync(copy.Path, version);
        Task answer = copy.IsConfirmed ? request : Task.WhenAny(request, service.RequestAsync(copy.Path, 0));
        await answer.WaitAsync(ArrivalLimit).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!request.IsCompleted)
        {
            await Task.WhenAny(request, service.RequestAsync(copy.Path, 0)).ConfigureAwait(false);
        }

        try
        {
            return await request.WaitAsync(ResponseLimit).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is SnapshotVersionNotAvailableException or TimeoutException)
        {
            return null;
        }
    }

    private DocumentCopy GetCopy(string path)
    {
        lock (sync)
        {
            if (!copies.TryGetValue(path, out var copy))
            {
                copy = new DocumentCopy(path);
                copies[path] = copy;
            }

            return copy;
        }
    }

    private void Discard(string path, DocumentCopy copy)
    {
        lock (sync)
        {
            if (copies.TryGetValue(path, out var current) && (current == copy))
            {
                Replace(path);
            }
        }
    }

    private void Replace(string path)
    {
        if (copies.TryGetValue(path, out var copy))
        {
            copies[path] = copy.Next();
        }
    }
}
