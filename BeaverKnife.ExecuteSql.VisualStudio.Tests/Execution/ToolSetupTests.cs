namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.Core.Configuration;

public sealed class ToolSetupTests
{
    [Theory]
    [InlineData("", false, "dotnet tool install BeaverKnife.ExecuteSql.Tool.Sqlite -g")]
    [InlineData("", true, "dotnet tool update BeaverKnife.ExecuteSql.Tool.Sqlite -g")]
    [InlineData(@"C:\Tools", false, @"dotnet tool install BeaverKnife.ExecuteSql.Tool.Sqlite --tool-path C:\Tools")]
    [InlineData(@"C:\My Tools", true, @"dotnet tool update BeaverKnife.ExecuteSql.Tool.Sqlite --tool-path ""C:\My Tools""")]
    public void CommandLineIsShown(string folder, bool isUpdate, string expected)
    {
        Assert.Equal(expected, new ToolSetup(DatabaseProvider.Sqlite, folder, isUpdate).CommandLine);
    }

    [Theory]
    [InlineData(false, "Install", "Installing", "'execute-sql-sqlite' was installed.")]
    [InlineData(true, "Update", "Updating", "'execute-sql-sqlite' was updated.")]
    public void TextDependsOnKind(bool isUpdate, string title, string progress, string result)
    {
        var setup = new ToolSetup(DatabaseProvider.Sqlite, string.Empty, isUpdate);

        Assert.Equal((title, progress, result), (setup.Title, setup.Progress, setup.Result));
    }
}
