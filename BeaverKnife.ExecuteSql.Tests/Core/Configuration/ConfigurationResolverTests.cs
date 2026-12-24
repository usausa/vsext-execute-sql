namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ConfigurationResolverTests
{
    [Theory]
    [InlineData(ConfigurationKeys.FileName)]
    [InlineData(ConfigurationKeys.UserFileName)]
    public void NearestDirectoryIsFound(string fileName)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, "{}");
        temp.Write(Path.Combine("Near", fileName), "{}");
        Directory.CreateDirectory(temp.Combine("Near/Sql/Sub"));
        Directory.CreateDirectory(temp.Combine("Other"));

        Assert.Equal(temp.Combine("Near"), ConfigurationResolver.Find(temp.Combine("Near") + Path.DirectorySeparatorChar));
        Assert.Equal(temp.Combine("Near"), ConfigurationResolver.Find(temp.Combine("Near/Sql/Sub")));
        Assert.Equal(temp.Path, ConfigurationResolver.Find(temp.Combine("Near/../Other")));
    }

    [Fact]
    public void DirectoryIsNotFoundWithoutFile()
    {
        using var temp = new TempDirectory();
        Directory.CreateDirectory(temp.Combine(ConfigurationKeys.FileName));

        Assert.Null(ConfigurationResolver.Find(temp.Path));
    }

    [Fact]
    public void AllKeysAreApplied()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """
            {
              "$schema": "https://example.com/execute-sql.schema.json",
              // Shared
              "connections": {
                "sqlite": { "provider": "sqlite", "connectionString": "Data Source=app.db" },
                "sqlserver": { "provider": "sqlserver", "connectionString": "Server=a;Password=${env:NAME}", "confirm": "changes" },
                "postgres": { "provider": "postgres", "connectionString": "Host=a", "confirm": "never" },
                "mysql": { "provider": "mysql", "connectionString": "", "confirm": "withoutWhere" },
              },
              "selectedConnection": "postgres",
              "maxRows": 0,
              "maxCellLength": 2147483647,
              "commandTimeout": 30
            }
            """);

        var result = ConfigurationResolver.Resolve(temp.Path);

        Assert.Empty(result.Errors);
        Assert.Equal(temp.Path, result.Directory);
        Assert.Equal(
            [
                ("sqlite", DatabaseProvider.Sqlite, "Data Source=app.db", ConfirmMode.WithoutWhere),
                ("sqlserver", DatabaseProvider.SqlServer, "Server=a;Password=${env:NAME}", ConfirmMode.Changes),
                ("postgres", DatabaseProvider.Postgres, "Host=a", ConfirmMode.Never),
                ("mysql", DatabaseProvider.MySql, string.Empty, ConfirmMode.WithoutWhere)
            ],
            result.Settings!.Connections.Select(static x => (x.Name, x.Provider, x.ConnectionString, x.Confirm)));
        Assert.Equal("postgres", result.Settings.SelectedConnection);
        Assert.Equal(0, result.Settings.MaxRows);
        Assert.Equal(Int32.MaxValue, result.Settings.MaxCellLength);
        Assert.Equal(30, result.Settings.CommandTimeout);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{}")]
    [InlineData("""{ "connections": {} }""")]
    public void DefaultsAreUsedWithoutKeys(string? content)
    {
        using var temp = new TempDirectory();
        if (content is not null)
        {
            temp.Write(ConfigurationKeys.FileName, content);
        }

        var result = ConfigurationResolver.Resolve(temp.Path);

        Assert.Empty(result.Errors);
        Assert.Empty(result.Settings!.Connections);
        Assert.Null(result.Settings.SelectedConnection);
        Assert.Equal(1000, result.Settings.MaxRows);
        Assert.Equal(65535, result.Settings.MaxCellLength);
        Assert.Equal(0, result.Settings.CommandTimeout);
    }

    [Fact]
    public void UserFileOverridesEachKey()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """
            {
              "connections": {
                "dev": { "provider": "sqlserver", "connectionString": "Server=dev" },
                "test": { "provider": "sqlserver", "connectionString": "Server=test", "confirm": "changes" },
                "own": { "provider": "postgres" }
              },
              "selectedConnection": "dev",
              "maxRows": 10,
              "maxCellLength": 20,
              "commandTimeout": 30
            }
            """);
        temp.Write(ConfigurationKeys.UserFileName, """
            {
              "connections": {
                "own": { "connectionString": "Host=own" },
                "local": { "provider": "sqlite", "connectionString": "Data Source=local.db" },
                "test": { "connectionString": "Server=mine" }
              },
              "selectedConnection": "local",
              "maxCellLength": 40
            }
            """);

        var result = ConfigurationResolver.Resolve(temp.Path);

        Assert.Empty(result.Errors);
        Assert.Equal(
            [
                ("dev", DatabaseProvider.SqlServer, "Server=dev", ConfirmMode.WithoutWhere),
                ("test", DatabaseProvider.SqlServer, "Server=mine", ConfirmMode.Changes),
                ("own", DatabaseProvider.Postgres, "Host=own", ConfirmMode.WithoutWhere),
                ("local", DatabaseProvider.Sqlite, "Data Source=local.db", ConfirmMode.WithoutWhere)
            ],
            result.Settings!.Connections.Select(static x => (x.Name, x.Provider, x.ConnectionString, x.Confirm)));
        Assert.Equal("local", result.Settings.SelectedConnection);
        Assert.Equal(10, result.Settings.MaxRows);
        Assert.Equal(40, result.Settings.MaxCellLength);
        Assert.Equal(30, result.Settings.CommandTimeout);
    }

    [Theory]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "Data Source=a.db" } }, "selectedConnection": "b" }""", "a")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "" }, "b": { "provider": "sqlite", "connectionString": "" } }, "selectedConnection": "b" }""", "b")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "" }, "A": { "provider": "sqlite", "connectionString": "" } }, "selectedConnection": "A" }""", "A")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "" }, "b": { "provider": "sqlite", "connectionString": "" } }, "selectedConnection": "B" }""", null)]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "" }, "b": { "provider": "sqlite", "connectionString": "" } } }""", null)]
    [InlineData("""{ "selectedConnection": "a" }""", null)]
    public void ConnectionIsFoundFromSelection(string content, string? expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.UserFileName, content);

        var result = ConfigurationResolver.Resolve(temp.Path);

        Assert.Empty(result.Errors);
        Assert.Equal(expected, result.Settings!.FindConnection()?.Name);
    }

    [Theory]
    [InlineData("""{ "$schema": 1 }""", "Invalid value for '$schema'. Use a string.")]
    [InlineData("""{ "connection": {} }""", "Unknown key 'connection'.")]
    [InlineData("""{ "Connections": {} }""", "Unknown key 'Connections'.")]
    [InlineData("""{ "connections": [] }""", "Invalid value for 'connections'. Use an object.")]
    [InlineData("""{ "connections": { "a": "Server=a" } }""", "Invalid value for 'connections.a'. Use an object.")]
    [InlineData("""{ "connections": { "a": { "toolPath": "x" } } }""", "Unknown key 'connections.a.toolPath'.")]
    [InlineData("""{ "connections": { "a": { "provider": "oracle" } } }""", "Invalid value for 'connections.a.provider'. Use one of 'sqlite', 'sqlserver', 'postgres', 'mysql'.")]
    [InlineData("""{ "connections": { "a": { "provider": "SQLite" } } }""", "Invalid value for 'connections.a.provider'. Use one of 'sqlite', 'sqlserver', 'postgres', 'mysql'.")]
    [InlineData("""{ "connections": { "a": { "provider": null } } }""", "Invalid value for 'connections.a.provider'. Use one of 'sqlite', 'sqlserver', 'postgres', 'mysql'.")]
    [InlineData("""{ "connections": { "a": { "connectionString": 1 } } }""", "Invalid value for 'connections.a.connectionString'. Use a string.")]
    [InlineData("""{ "connections": { "a": { "confirm": true } } }""", "Invalid value for 'connections.a.confirm'. Use one of 'withoutWhere', 'changes', 'never'.")]
    [InlineData("""{ "connections": { "a": { "confirm": "always" } } }""", "Invalid value for 'connections.a.confirm'. Use one of 'withoutWhere', 'changes', 'never'.")]
    [InlineData("""{ "selectedConnection": null }""", "Invalid value for 'selectedConnection'. Use a string.")]
    [InlineData("""{ "maxRows": -1 }""", "Invalid value for 'maxRows'. Use an integer from 0 to 2147483647.")]
    [InlineData("""{ "maxRows": 2147483648 }""", "Invalid value for 'maxRows'. Use an integer from 0 to 2147483647.")]
    [InlineData("""{ "maxCellLength": 1.5 }""", "Invalid value for 'maxCellLength'. Use an integer from 0 to 2147483647.")]
    [InlineData("""{ "commandTimeout": "30" }""", "Invalid value for 'commandTimeout'. Use an integer from 0 to 2147483647.")]
    [InlineData("""{ "maxRows": 1, "maxRows": 2 }""", "Duplicate key 'maxRows'.")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "connectionString": "" }, "a": {} } }""", "Duplicate key 'connections.a'.")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite", "provider": "mysql", "connectionString": "" } } }""", "Duplicate key 'connections.a.provider'.")]
    [InlineData("""{ "connections": { "a": { "connectionString": "" } } }""", "Missing key 'connections.a.provider'.")]
    [InlineData("""{ "connections": { "a": { "provider": "sqlite" } } }""", "Missing key 'connections.a.connectionString'.")]
    [InlineData("", "The configuration file is not valid JSON.")]
    [InlineData("""{ "maxRows": 1 """, "The configuration file is not valid JSON.")]
    [InlineData("[]", "The configuration file must contain a JSON object.")]
    [InlineData("{} {}", "The configuration file is not valid JSON.")]
    public void InvalidContentIsReported(string content, string message)
    {
        using var temp = new TempDirectory();
        foreach (var fileName in new[] { ConfigurationKeys.FileName, ConfigurationKeys.UserFileName })
        {
            var path = temp.Write(fileName, content);

            var result = ConfigurationResolver.Resolve(temp.Path);

            Assert.Equal([new ConfigurationError(path, 1, message)], result.Errors);
            Assert.Null(result.Settings);
            File.Delete(path);
        }
    }

    [Fact]
    public void ErrorsHaveLines()
    {
        using var temp = new TempDirectory();
        var shared = temp.Write(ConfigurationKeys.FileName, """
            {
              "connections": {
                "a": {
                  "provider": "x",
                  "password": "secret"
                },
                "a": {}
              },
              /*
              */
              "maxRows":
                "x"
            }
            """.ReplaceLineEndings("\r\n"));
        var user = temp.Write(ConfigurationKeys.UserFileName, """
            {
              "connections": {
                "b": {}
              },
              "maxRow": 1
            }
            """.ReplaceLineEndings("\n"));

        var errors = ConfigurationResolver.Resolve(temp.Path).Errors;

        Assert.Equal([(shared, 4), (shared, 5), (shared, 7), (shared, 11), (user, 5)], errors.Select(static x => (x.Path, x.Line!.Value)));
        Assert.DoesNotContain(errors, static x => x.Message.Contains("secret", StringComparison.Ordinal));
    }

    [Fact]
    public void MissingKeysAreReportedWhereConnectionIsDefined()
    {
        using var temp = new TempDirectory();
        var shared = temp.Write(ConfigurationKeys.FileName, """
            {
              "connections": {
                "a": { "provider": "sqlite", "connectionString": "" },
                "b": { "provider": "sqlite" }
              }
            }
            """);
        var user = temp.Write(ConfigurationKeys.UserFileName, """
            {
              "connections": {
                "b": { "confirm": "changes" },
                "a": { "confirm": "changes" },
                "c": {}
              }
            }
            """);

        var result = ConfigurationResolver.Resolve(temp.Path);

        Assert.Equal(
            [
                new ConfigurationError(shared, 4, "Missing key 'connections.b.connectionString'."),
                new ConfigurationError(user, 5, "Missing key 'connections.c.provider'."),
                new ConfigurationError(user, 5, "Missing key 'connections.c.connectionString'.")
            ],
            result.Errors);
        Assert.Null(result.Settings);
    }

    [Fact]
    public void MissingKeysAreNotReportedWithoutSharedContent()
    {
        using var temp = new TempDirectory();
        var shared = temp.Write(ConfigurationKeys.FileName, "{\n  \"connections\": {\n    x\n");
        temp.Write(ConfigurationKeys.UserFileName, """{ "connections": { "a": { "connectionString": "" } } }""");

        var result = ConfigurationResolver.Resolve(temp.Path);

        Assert.Equal([new ConfigurationError(shared, 3, "The configuration file is not valid JSON.")], result.Errors);
        Assert.Null(result.Settings);
    }

    [Theory]
    [InlineData("Server=a;secret")]
    [InlineData("Password='secret")]
    public void InvalidConnectionStringIsNotShown(string connectionString)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "connections": { "a": { "provider": "sqlserver", "connectionString": "{{connectionString}}" } } }""");

        var error = Assert.Single(ConfigurationResolver.Resolve(temp.Path).Errors);

        Assert.StartsWith("Invalid value for 'connections.a.connectionString'. Format of the initialization string", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConnectionStringIsNotShown()
    {
        var connection = new ConnectionSettings { Name = "a", Provider = DatabaseProvider.Sqlite, ConnectionString = "Password=secret" };
        var settings = new ExecutionSettings { Connections = [connection] };

        Assert.DoesNotContain("secret", $"{connection} {settings} {new ResolvedConfiguration("Sql", settings, [])}", StringComparison.Ordinal);
    }

    [Fact]
    public void ByteOrderMarkIsSkipped()
    {
        using var temp = new TempDirectory();
        temp.WriteBytes(ConfigurationKeys.FileName, [.. Encoding.UTF8.Preamble, .. """{ "maxRows": 1 }"""u8]);

        Assert.Equal(1, ConfigurationResolver.Resolve(temp.Path).Settings?.MaxRows);
    }

    [Fact]
    public void OtherEncodingIsReported()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes(ConfigurationKeys.FileName, [.. Encoding.Unicode.Preamble, .. Encoding.Unicode.GetBytes("{}")]);

        Assert.Equal([new ConfigurationError(path, 1, "The configuration file is not UTF-8.")], ConfigurationResolver.Resolve(temp.Path).Errors);
    }

    [Fact]
    public void UnreadableFileIsReported()
    {
        using var temp = new TempDirectory();
        var path = temp.Write(ConfigurationKeys.FileName, "{}");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var result = ConfigurationResolver.Resolve(temp.Path);

        var error = Assert.Single(result.Errors);
        Assert.Equal(path, error.Path);
        Assert.Null(error.Line);
        Assert.Null(result.Settings);
    }
}
