namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

public sealed class StatusTextTests
{
    [Theory]
    [InlineData(0, false, "Installing... 0 s  |  dev")]
    [InlineData(1999, false, "Installing... 1 s  |  dev")]
    [InlineData(3_600_000, false, "Installing... 3,600 s  |  dev")]
    [InlineData(2000, true, "Canceling... 2 s  |  dev")]
    public void ElapsedTimeIsShown(int milliseconds, bool isCanceling, string expected)
    {
        Assert.Equal(expected, StatusText.FormatRunning("Installing", TimeSpan.FromMilliseconds(milliseconds), "dev", isCanceling));
    }
}
