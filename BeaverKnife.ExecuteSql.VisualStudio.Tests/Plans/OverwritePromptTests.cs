namespace BeaverKnife.ExecuteSql.VisualStudio.Plans;

public sealed class OverwritePromptTests
{
    [Fact]
    public void MessageShowsFileName()
    {
        Assert.Equal("'query.sqlplan' already exists. Do you want to replace it?", OverwritePrompt.CreateMessage(@"C:\App\query.sqlplan"));
    }

    [Fact]
    public void CancelIsDefault()
    {
        var options = OverwritePrompt.CreateOptions();

        Assert.Equal([true, false], options.Choices.Select(static x => x.Value));
        Assert.Equal(1, options.DefaultChoiceIndex);
        Assert.False(options.DismissedReturns);
    }
}
