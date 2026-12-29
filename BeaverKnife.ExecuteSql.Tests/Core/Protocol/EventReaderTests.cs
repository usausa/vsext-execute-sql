namespace BeaverKnife.ExecuteSql.Core.Protocol;

using System.Text.Json;

using BeaverKnife.ExecuteSql.Core.Plans;

public sealed class EventReaderTests
{
    [Fact]
    public void EventsAreRead()
    {
        Assert.All(
            EventExamples.All,
            static x =>
            {
                var actual = EventReader.Read(x.Line);
                Assert.IsType(x.Event.GetType(), actual);
                Assert.Equivalent(x.Event, actual, true);
            });
    }

    [Fact]
    public void UnknownEventIsSkipped()
    {
        Assert.Null(EventReader.Read("""{"event":"progress","percent":10}"""));
    }

    [Fact]
    public void UnknownKeysAreSkipped()
    {
        Assert.Equal(new EndEvent(ExecutionStatus.Ok, 1), EventReader.Read("""{"event":"end","status":"ok","elapsedMs":1,"rows":5}"""));
    }

    [Fact]
    public void UnknownNamesHaveDefaults()
    {
        var resultSet = Assert.IsType<ResultSetEvent>(EventReader.Read("""{"event":"resultSet","index":0,"columns":[{"name":"a","type":"date","kind":"date"}]}"""));

        Assert.Equal(new ResultColumn("a", "date", ColumnKind.Text, null), Assert.Single(resultSet.Columns));
        Assert.Equal(PlanKind.Other, Assert.IsType<PlanEvent>(EventReader.Read("""{"event":"plan","mode":"actual","format":"a","raw":"","statement":{"text":"","type":"","root":{"id":1,"kind":"new","name":"a"}}}""")).Statement.Root.Kind);
        Assert.Equal(new MessageEvent(MessageSeverity.Info, "a"), EventReader.Read("""{"event":"message","severity":"debug","text":"a"}"""));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Unhandled exception.")]
    [InlineData("1")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"event":1}""")]
    [InlineData("""{"event":"start","id":1,"protocol":1,"tool":"1.0.0"}""")]
    [InlineData("""{"event":"confirm","id":1,"reason":"other","statements":[],"dataSource":"a"}""")]
    [InlineData("""{"event":"confirm","id":1,"reason":"changes","statements":[1],"dataSource":"a"}""")]
    [InlineData("""{"event":"resultSet","index":0,"columns":[1]}""")]
    [InlineData("""{"event":"rows","index":0,"rows":[[1]]}""")]
    [InlineData("""{"event":"rows","index":0,"rows":[1]}""")]
    [InlineData("""{"event":"rows","index":0,"rows":{}}""")]
    [InlineData("""{"event":"error","text":"a","line":1.5}""")]
    [InlineData("""{"event":"plan","mode":"other","format":"a","raw":"","statement":{"text":"","type":"","root":{"id":1,"kind":"join","name":"a"}}}""")]
    [InlineData("""{"event":"plan","mode":"actual","format":"a","raw":"","statement":{"text":"","type":""}}""")]
    [InlineData("""{"event":"plan","mode":"actual","format":"a","raw":"","statement":{"text":"","type":"","root":{"id":1,"kind":"join","name":"a","properties":{"b":1}}}}""")]
    [InlineData("""{"event":"plan","mode":"actual","format":"a","raw":"","statement":{"text":"","type":"","root":{"id":1,"kind":"join","name":"a","cost":"1"}}}""")]
    [InlineData("""{"event":"end","status":"done","elapsedMs":1}""")]
    [InlineData("""{"event":"end","status":"ok","elapsedMs":"1"}""")]
    [InlineData("""{"event":"end","status":"ok","elapsedMs":1}{}""")]
    public void InvalidLineIsRejected(string line)
    {
        Assert.ThrowsAny<JsonException>(() => EventReader.Read(line));
    }
}
