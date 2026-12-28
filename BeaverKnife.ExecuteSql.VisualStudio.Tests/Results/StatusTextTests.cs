namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

public sealed class StatusTextTests
{
    [Theory]
    [InlineData(0, false, "Executing... 0 s  |  dev")]
    [InlineData(1999, false, "Executing... 1 s  |  dev")]
    [InlineData(3_600_000, false, "Executing... 3,600 s  |  dev")]
    [InlineData(2000, true, "Canceling... 2 s  |  dev")]
    public void ElapsedTimeIsShown(int milliseconds, bool isCanceling, string expected)
    {
        Assert.Equal(expected, StatusText.FormatRunning(TimeSpan.FromMilliseconds(milliseconds), "dev", isCanceling));
    }
}
