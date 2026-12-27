namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

public sealed class ResultTabTests
{
    [Fact]
    public void ChangesWaitUntilReady()
    {
        var tab = new MessageTab();
        tab.Change(() => tab.Rows.Add(new MessageRow(MessageKind.Information, "a")));
        tab.Change(() => tab.Rows.Add(new MessageRow(MessageKind.Information, "b")));
        tab.IsReady = false;
        Assert.Empty(tab.Rows);

        tab.IsReady = true;
        tab.IsReady = true;
        tab.Change(() => tab.Rows.Add(new MessageRow(MessageKind.Information, "c")));

        Assert.Equal(["a", "b", "c"], tab.Rows.Select(static x => x.Text));
    }
}
