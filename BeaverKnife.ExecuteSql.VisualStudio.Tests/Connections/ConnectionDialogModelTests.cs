namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class ConnectionDialogModelTests
{
    private const string Message = @"Select the connection for the SQL files in 'C:\App'.";

    [Theory]
    [InlineData(null, 0, Message)]
    [InlineData("b", 1, Message)]
    [InlineData("x", 0, "The connection 'x' no longer exists. " + Message)]
    public void SelectionIsShown(string? selected, int expectedIndex, string expectedMessage)
    {
        var settings = new ExecutionSettings
        {
            Connections =
            [
                new ConnectionSettings { Name = "a", Provider = DatabaseProvider.Postgres, ConnectionString = "Host=db;Database=app;Password=secret" },
                new ConnectionSettings { Name = "b", Provider = DatabaseProvider.MySql, ConnectionString = "Server=db" }
            ],
            SelectedConnection = selected
        };

        var model = new ConnectionDialogModel(new ConnectionConfiguration(@"C:\App", settings));

        Assert.Equal((expectedIndex, expectedMessage), (model.SelectedIndex, model.Message));
        Assert.Equal([("a (PostgreSQL)", "db / app"), ("b (MySQL)", "db")], model.Items.Select(static x => (x.Title, x.Target)));
    }
}
