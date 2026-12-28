namespace BeaverKnife.ExecuteSql.VisualStudio.Connections;

using BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class ConnectionListTests : IDisposable
{
    private const string TwoConnections = """{ "connections": { "dev": { "provider": "sqlite", "connectionString": "Data Source=app.db" }, "prod": { "provider": "sqlserver", "connectionString": "Server=db" } } }""";

    private const string OneConnection = """{ "connections": { "dev": { "provider": "sqlite", "connectionString": "Data Source=app.db" } } }""";

    private readonly TempDirectory directory = new();

    private readonly List<ConfigurationError> errors = [];

    private readonly ConnectionList list;

    public ConnectionListTests()
    {
        list = new ConnectionList { SaveFailed = errors.Add };
    }

    private string UserPath => Path.Combine(directory.Path, ConfigurationKeys.UserFileName);

    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void ConnectionsAreShown()
    {
        directory.Write(ConfigurationKeys.FileName, TwoConnections);
        directory.Write(ConfigurationKeys.UserFileName, """{ "selectedConnection": "prod" }""");
        Refresh();

        var choices = Assert.Single(list.Choices);
        Assert.Equal(["dev (SQLite)", "prod (SQL Server)"], choices.Items.Select(static x => x.Title));
        Assert.Equal(1, choices.SelectedIndex);
    }

    [Theory]
    [InlineData(OneConnection, 0)]
    [InlineData(TwoConnections, -1)]
    public void ConnectionWithoutSelectionIsShown(string content, int expected)
    {
        directory.Write(ConfigurationKeys.FileName, content);
        Refresh();

        Assert.Equal(expected, list.Choices[0].SelectedIndex);
    }

    [Fact]
    public void SelectionIsSaved()
    {
        directory.Write(ConfigurationKeys.FileName, TwoConnections);
        directory.Write(ConfigurationKeys.UserFileName, "{}");
        Refresh();
        list.Choices[0].SelectedIndex = 1;

        Assert.Equal("prod", ConfigurationResolver.Resolve(directory.Path).Settings?.SelectedConnection);
        Assert.Equal(1, list.Choices[0].SelectedIndex);
    }

    [Fact]
    public async Task CreatedFileInGitIsWarned()
    {
        var warning = new TaskCompletionSource<string>();
        list.Warned = warning.SetResult;
        await directory.InitializeGitAsync("!*.user");
        directory.Write(ConfigurationKeys.FileName, TwoConnections);
        Refresh();
        list.Choices[0].SelectedIndex = 1;

        Assert.StartsWith("'.execute-sql.json.user' is not ignored", await warning.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void SameSelectionIsNotSaved(int index)
    {
        directory.Write(ConfigurationKeys.FileName, OneConnection);
        Refresh();
        list.Choices[0].SelectedIndex = index;

        Assert.False(File.Exists(UserPath));
        Assert.Equal(0, list.Choices[0].SelectedIndex);
    }

    [Fact]
    public void FailedSelectionIsRestored()
    {
        directory.Write(ConfigurationKeys.FileName, TwoConnections);
        Refresh();
        directory.Write(ConfigurationKeys.UserFileName, "{");
        var choices = list.Choices[0];
        var names = new List<string?>();
        choices.PropertyChanged += (_, e) => names.Add(e.PropertyName);
        choices.SelectedIndex = 1;

        Assert.Equal(UserPath, Assert.Single(errors).Path);
        Assert.Equal(-1, choices.SelectedIndex);
        Assert.Equal([nameof(ConnectionChoices.SelectedIndex)], names);
    }

    [Fact]
    public void OnlySelectionIsUpdatedForSameConnections()
    {
        directory.Write(ConfigurationKeys.FileName, TwoConnections);
        Refresh();
        var choices = list.Choices[0];
        var names = new List<string?>();
        choices.PropertyChanged += (_, e) => names.Add(e.PropertyName);
        Refresh();
        directory.Write(ConfigurationKeys.UserFileName, """{ "selectedConnection": "prod" }""");
        Refresh();

        Assert.Same(choices, Assert.Single(list.Choices));
        Assert.Equal(1, choices.SelectedIndex);
        Assert.Equal([nameof(ConnectionChoices.SelectedIndex)], names);
    }

    [Fact]
    public void ListIsReplacedForAnotherConfiguration()
    {
        using var other = new TempDirectory();
        directory.Write(ConfigurationKeys.FileName, TwoConnections);
        other.Write(ConfigurationKeys.FileName, TwoConnections);
        var userPath = other.Write(ConfigurationKeys.UserFileName, "{}");
        Refresh();
        list.Refresh(other.Path);
        list.Choices[0].SelectedIndex = 0;

        Assert.False(File.Exists(UserPath));
        Assert.Contains("dev", File.ReadAllText(userPath), StringComparison.Ordinal);
    }

    [Fact]
    public void ListIsReplacedForChangedConnections()
    {
        directory.Write(ConfigurationKeys.FileName, TwoConnections);
        Refresh();
        directory.Write(ConfigurationKeys.FileName, OneConnection);
        Refresh();

        Assert.Equal(["dev (SQLite)"], Assert.Single(list.Choices).Items.Select(static x => x.Title));
    }

    [Fact]
    public void ListIsClearedWithoutConnections()
    {
        directory.Write(ConfigurationKeys.FileName, OneConnection);
        Refresh();
        directory.Write(ConfigurationKeys.FileName, "{}");
        Refresh();

        Assert.Empty(list.Choices);
    }

    private void Refresh()
    {
        list.Refresh(directory.Path);
    }
}
