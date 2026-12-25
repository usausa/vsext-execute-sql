namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;

internal static class SqlDecoder
{
    private const char ByteOrderMark = '\uFEFF';

    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static readonly UnicodeEncoding Utf16LittleEndian = new(false, true, true);

    private static readonly UnicodeEncoding Utf16BigEndian = new(true, true, true);

    public static string Decode(byte[] bytes)
    {
        Encoding encoding = bytes switch
        {
            [0xFF, 0xFE, ..] => Utf16LittleEndian,
            [0xFE, 0xFF, ..] => Utf16BigEndian,
            _ => Utf8
        };
        var text = encoding.GetString(bytes);
        return text.StartsWith(ByteOrderMark) ? text[1..] : text;
    }
}
