namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

public sealed class OutputWriterTests
{
    [Fact]
    public void TextIsWrittenAsUtf8()
    {
        using var stream = new MemoryStream();
        using var writer = OutputWriter.Create(stream);

        writer.Write("日本😀\uD83D");
        writer.Flush();

        Assert.Equal("日本😀\uFFFD", Encoding.UTF8.GetString(stream.ToArray()));
    }
}
