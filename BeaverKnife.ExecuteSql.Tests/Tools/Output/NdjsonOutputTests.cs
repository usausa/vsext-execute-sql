namespace BeaverKnife.ExecuteSql.Tools.Output;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class NdjsonOutputTests
{
    [Fact]
    public async Task EventIsSentImmediately()
    {
        using var stream = new MemoryStream();
        var buffered = new BufferedStream(stream);
        await using var bufferedScope = buffered.ConfigureAwait(true);
        using var output = new NdjsonOutput(buffered);

        output.Write(new MessageEvent(MessageSeverity.Info, "日本"));
        var first = Encoding.UTF8.GetString(stream.ToArray());
        output.Write(new MessageEvent(MessageSeverity.Warning, "b"));

        Assert.Equal("""{"event":"message","severity":"info","text":"日本"}""" + "\n", first);
        Assert.Equal(first + """{"event":"message","severity":"warning","text":"b"}""" + "\n", Encoding.UTF8.GetString(stream.ToArray()));
    }
}
