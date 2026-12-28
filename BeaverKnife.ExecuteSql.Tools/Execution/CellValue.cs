namespace BeaverKnife.ExecuteSql.Tools.Execution;

public readonly record struct CellValue(string? Text, long Length)
{
    public bool IsCut => Text?.Length < Length;

    public static CellValue FromText(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return new CellValue(text, text.Length);
        }

        var length = (maxLength > 0) && Char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
        return new CellValue(text[..length], text.Length);
    }

    public static CellValue FromBytes(ReadOnlySpan<byte> value, int maxLength)
    {
        var part = value[..Math.Min(value.Length, maxLength / 2)];
        var text = String.Create(2 + (2 * part.Length), part, static (buffer, source) =>
        {
            "0x".CopyTo(buffer);
            Convert.TryToHexString(source, buffer[2..], out _);
        });
        return new CellValue(text.Length > maxLength ? text[..maxLength] : text, 2 + (2L * value.Length));
    }
}
