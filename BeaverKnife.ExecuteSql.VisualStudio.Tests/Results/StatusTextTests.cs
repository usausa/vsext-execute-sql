namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

public sealed class StatusTextTests
{
    [Theory]
    [InlineData(0, "Executing... 0 s  |  dev")]
    [InlineData(1999, "Executing... 1 s  |  dev")]
    [InlineData(3_600_000, "Executing... 3,600 s  |  dev")]
    public void ElapsedTimeIsShown(int milliseconds, string expected)
    {
        Assert.Equal(expected, StatusText.FormatRunning(TimeSpan.FromMilliseconds(milliseconds), "dev"));
    }
}
