namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

internal sealed class DocumentCopy
{
    private const int FirstIndex = 16;

    private readonly string documentPath;

    private readonly int index;

    public DocumentCopy(string documentPath)
        : this(documentPath, FirstIndex)
    {
    }

    private DocumentCopy(string documentPath, int index)
    {
        this.documentPath = documentPath;
        this.index = index;
        Path = CreatePath(documentPath, index);
    }

    public string Path { get; }

    public bool IsConfirmed { get; set; }

    public DocumentCopy Next() => new(documentPath, index + 1);

    private static string CreatePath(string path, int index)
    {
        var characters = path.ToCharArray();
        for (var i = characters.Length - 1; (i >= 0) && (index > 0); i--)
        {
            if (Char.IsAsciiLetter(characters[i]))
            {
                characters[i] ^= (index & 1) != 0 ? ' ' : '\0';
                index >>= 1;
            }
        }

        return new string(characters);
    }
}
