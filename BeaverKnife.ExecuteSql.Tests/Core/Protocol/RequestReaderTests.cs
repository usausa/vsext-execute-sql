namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Text.Json;
using System.Text.Json.Nodes;

public sealed class RequestReaderTests
{
    private const string Example = """{"protocol":1,"id":2,"connectionString":"Server=a","baseDirectory":"D:\\Work","sql":"SELECT 1\n","maxRows":3,"maxCellLength":4,"commandTimeout":5,"plan":"actual","confirm":"changes","continueOnError":true}""";

    [Fact]
    public void RequestIsRead()
    {
        var request = RequestReader.ReadRequest(Example);

        Assert.Equal(2, request.Id);
        Assert.Equal("Server=a", request.ConnectionString);
        Assert.Equal("""D:\Work""", request.BaseDirectory);
        Assert.Equal("SELECT 1\n", request.Sql);
        Assert.Equal(3, request.MaxRows);
        Assert.Equal(4, request.MaxCellLength);
        Assert.Equal(5, request.CommandTimeout);
        Assert.Equal(PlanMode.Actual, request.Plan);
        Assert.Equal(ConfirmMode.Changes, request.Confirm);
        Assert.True(request.ContinueOnError);
        Assert.Equal(Example, RequestWriter.WriteRequest(request));
    }

    [Fact]
    public void ConnectionStringIsNotShown()
    {
        Assert.DoesNotContain("Server=a", RequestReader.ReadRequest(Example).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void EveryKeyIsRequired()
    {
        Assert.All(
            JsonNode.Parse(Example)!.AsObject().Select(static x => x.Key),
            static key => Assert.Equal($"Missing key '{key}'.", GetError(Replace(key, null))));
    }

    [Theory]
    [InlineData("protocol", "2", "Protocol '2' is not supported.")]
    [InlineData("protocol", "\"1\"", "Invalid value for 'protocol'.")]
    [InlineData("id", "1.5", "Invalid value for 'id'.")]
    [InlineData("connectionString", "null", "Invalid value for 'connectionString'.")]
    [InlineData("maxRows", "-1", "Invalid value for 'maxRows'.")]
    [InlineData("maxCellLength", "-1", "Invalid value for 'maxCellLength'.")]
    [InlineData("commandTimeout", "2147483648", "Invalid value for 'commandTimeout'.")]
    [InlineData("plan", "\"Actual\"", "Invalid value for 'plan'.")]
    [InlineData("confirm", "\"always\"", "Invalid value for 'confirm'.")]
    [InlineData("continueOnError", "\"true\"", "Invalid value for 'continueOnError'.")]
    [InlineData("parameters", "{}", "Unknown key 'parameters'.")]
    public void InvalidRequestIsRejected(string key, string value, string message)
    {
        Assert.Equal(message, GetError(Replace(key, value)));
    }

    [Fact]
    public void OtherProtocolIsReportedFirst()
    {
        Assert.Equal("Protocol '2' is not supported.", GetError("""{"id":"a","parameters":{},"protocol":2}"""));
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}{}")]
    public void InvalidLineIsRejected(string line)
    {
        Assert.ThrowsAny<JsonException>(() => RequestReader.ReadRequest(line));
        Assert.ThrowsAny<JsonException>(() => RequestReader.ReadAnswer(line));
    }

    [Fact]
    public void DuplicateKeyIsRejected()
    {
        Assert.ThrowsAny<JsonException>(() => RequestReader.ReadRequest($"{Example[..^1]},\"sql\":\"DELETE FROM A\"}}"));
        Assert.ThrowsAny<JsonException>(() => RequestReader.ReadAnswer("""{"id":1,"confirm":false,"confirm":true}"""));
    }

    [Theory]
    [InlineData("""{"id":1,"confirm":true}""", true)]
    [InlineData("""{ "confirm": false, "id": 1 }""", false)]
    public void AnswerIsRead(string line, bool expected)
    {
        Assert.Equal(new ConfirmAnswer(1, expected), RequestReader.ReadAnswer(line));
    }

    [Theory]
    [InlineData("""{"id":1}""", "Missing key 'confirm'.")]
    [InlineData("""{"confirm":true}""", "Missing key 'id'.")]
    [InlineData("""{"id":1,"confirm":"true"}""", "Invalid value for 'confirm'.")]
    [InlineData("""{"id":1,"confirm":true,"all":true}""", "Unknown key 'all'.")]
    public void InvalidAnswerIsRejected(string line, string message)
    {
        Assert.Equal(message, Assert.ThrowsAny<JsonException>(() => RequestReader.ReadAnswer(line)).Message);
    }

    private static string Replace(string key, string? value)
    {
        var root = JsonNode.Parse(Example)!.AsObject();
        root.Remove(key);
        if (value is not null)
        {
            root.Add(key, JsonNode.Parse(value));
        }

        return root.ToJsonString();
    }

    private static string GetError(string line) =>
        Assert.ThrowsAny<JsonException>(() => RequestReader.ReadRequest(line)).Message;
}
