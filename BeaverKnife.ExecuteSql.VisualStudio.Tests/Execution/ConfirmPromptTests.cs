namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ConfirmPromptTests
{
    [Theory]
    [InlineData(ConfirmReason.Changes, "INSERT, DELETE will be executed on 'dev: app.db'.")]
    [InlineData(ConfirmReason.WithoutWhere, "INSERT, DELETE will be executed on 'dev: app.db'.\r\nThere is an UPDATE or DELETE without WHERE.")]
    [InlineData(ConfirmReason.Refused, "INSERT, DELETE will be executed on 'dev: app.db'.\r\nThe database refused to execute it as read-only.")]
    public void MessageShowsStatementsAndConnection(ConfirmReason reason, string expected)
    {
        Assert.Equal(expected, ConfirmPrompt.CreateMessage(new ConfirmEvent(1, reason, ["INSERT", "DELETE"], "app.db", null), "dev: app.db"));
    }

    [Fact]
    public void MessageShowsCauseOfRefusedPlan()
    {
        var value = new ConfirmEvent(1, ConfirmReason.PlanRefused, [], "db01", "Sales") { Text = "SHOWPLAN permission denied." };

        Assert.Equal("SHOWPLAN permission denied.\r\nSQL will be executed on 'dev'.\r\nIt will be executed without the execution plan.", ConfirmPrompt.CreateMessage(value, "dev"));
    }

    [Fact]
    public void CancelIsDefault()
    {
        var options = ConfirmPrompt.CreateOptions();

        Assert.Equal([true, false], options.Choices.Select(static x => x.Value));
        Assert.Equal(1, options.DefaultChoiceIndex);
        Assert.False(options.DismissedReturns);
    }
}
