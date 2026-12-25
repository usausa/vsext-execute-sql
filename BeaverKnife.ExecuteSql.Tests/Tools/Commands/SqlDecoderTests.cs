namespace BeaverKnife.ExecuteSql.Tools.Commands;

using System.Text;

public sealed class SqlDecoderTests
{
    private const string Sql = "SELECT '日本😀'";

    [Fact]
    public void Utf8IsRead()
    {
        Assert.Equal(Sql, SqlDecoder.Decode(Encoding.UTF8.GetBytes(Sql)));
        Assert.Equal(string.Empty, SqlDecoder.Decode([]));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void ByteOrderMarkIsRemoved(string name)
    {
        var encoding = Encoding.GetEncoding(name);

        Assert.Equal(Sql, SqlDecoder.Decode([.. encoding.GetPreamble(), .. encoding.GetBytes(Sql)]));
        Assert.Equal(string.Empty, SqlDecoder.Decode(encoding.GetPreamble()));
    }

    [Theory]
    [InlineData(new byte[] { 0x82, 0xA0 })]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x41 })]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x3D, 0xD8 })]
    [InlineData(new byte[] { 0xFE, 0xFF, 0xD8, 0x3D })]
    public void InvalidBytesAreRejected(byte[] bytes)
    {
        Assert.Throws<DecoderFallbackException>(() => SqlDecoder.Decode(bytes));
    }
}
