namespace BeaverKnife.ExecuteSql.Core.Configuration;

using System.Text;

public sealed class SelectionWriterTests
{
    private const string Backslash = "\\";

    public static TheoryData<string, string> Contents { get; } = new()
    {
        {
            """
            {
            }

            """,
            """
            {
              "selectedConnection": "dev"
            }

            """
        },
        {
            """
            {
              // Not yet
            }
            // End

            """,
            """
            {
              // Not yet
              "selectedConnection": "dev"
            }
            // End

            """
        },
        {
            """
            {
              // Own
              "connections": { "selectedConnection": { "provider": "mysql", "connectionString": "a=b;c={x}" } } // End }
            }
            """,
            """
            {
              // Own
              "connections": { "selectedConnection": { "provider": "mysql", "connectionString": "a=b;c={x}" } }, // End }
              "selectedConnection": "dev"
            }
            """
        },
        {
            """
            {
                "connections": {
                    "own": {}
                }

            }
            """,
            """
            {
                "connections": {
                    "own": {}
                },
                "selectedConnection": "dev"

            }
            """
        },
        { "{\n\t\"maxRows\": 10, /* } */\n}", "{\n\t\"maxRows\": 10, /* } */\n\t\"selectedConnection\": \"dev\",\n}" },
        {
            """
            {
              "maxRows": 10 /* , } */ , // End
            }
            """,
            """
            {
              "maxRows": 10 /* , } */ , // End
              "selectedConnection": "dev",
            }
            """
        },
        {
            """
            { "maxRows": 10,
                "maxCellLength": 20
            }
            """,
            """
            { "maxRows": 10,
                "maxCellLength": 20,
                "selectedConnection": "dev"
            }
            """
        },
        {
            """
            { "connections": {
                "own": {}
              }
            }
            """,
            """
            { "connections": {
                "own": {}
              },
              "selectedConnection": "dev"
            }
            """
        },
        {
            """
            {
              "selectedConnection": "old", // Before
              "maxRows": 10
            }
            """,
            """
            {
              "selectedConnection": "dev", // Before
              "maxRows": 10
            }
            """
        },
        {
            """
            {
              "maxRows": 10,
              "selectedConnection": /* : */ [ "old", {} ] // Before
            }
            """,
            """
            {
              "maxRows": 10,
              "selectedConnection": /* : */ "dev" // Before
            }
            """
        },
        { """{ "connections": {}, "maxRows": 10 }""", """{ "connections": {}, "maxRows": 10, "selectedConnection": "dev" }""" },
        { """{"maxRows":10,}""", """{"maxRows":10, "selectedConnection": "dev",}""" },
        { """{ "selectedConnection": null }""", """{ "selectedConnection": "dev" }""" },
        { $$"""{ "selected{{Backslash}}u0043onnection": "old" }""", $$"""{ "selected{{Backslash}}u0043onnection": "dev" }""" }
    };

    [Theory]
    [MemberData(nameof(Contents))]
    public void OnlySelectionIsChanged(string content, string expected)
    {
        foreach (var newLine in new[] { "\n", "\r\n" })
        {
            var actual = Encoding.UTF8.GetString(SelectionWriter.SetSelection(Encoding.UTF8.GetBytes(content.ReplaceLineEndings(newLine)), "dev")!);

            Assert.Equal(expected.ReplaceLineEndings(newLine), actual);
        }
    }

    [Theory]
    [InlineData("{}", "{\n  \"selectedConnection\": \"dev\"\n}")]
    [InlineData("{ /* Not yet */ }", "{ /* Not yet */\n  \"selectedConnection\": \"dev\"\n}")]
    public void SystemNewLineIsUsedWithoutLineBreak(string content, string expected)
    {
        var actual = Encoding.UTF8.GetString(SelectionWriter.SetSelection(Encoding.UTF8.GetBytes(content), "dev")!);

        Assert.Equal(expected.ReplaceLineEndings(), actual);
    }

    [Fact]
    public void FileIsCreated()
    {
        using var temp = new TempDirectory();

        Assert.Null(SelectionWriter.Write(temp.Path, "dev"));

        Assert.Equal("{\n  \"selectedConnection\": \"dev\"\n}\n".ReplaceLineEndings(), Encoding.UTF8.GetString(File.ReadAllBytes(temp.Combine(ConfigurationKeys.UserFileName))));
        Assert.False(File.Exists(temp.Combine(ConfigurationKeys.FileName)));
    }

    [Fact]
    public void ByteOrderMarkIsKept()
    {
        using var temp = new TempDirectory();
        var path = temp.WriteBytes(ConfigurationKeys.UserFileName, [.. Encoding.UTF8.Preamble, .. """{ "selectedConnection": "long name" }"""u8]);

        Assert.Null(SelectionWriter.Write(temp.Path, "a"));

        byte[] expected = [.. Encoding.UTF8.Preamble, .. """{ "selectedConnection": "a" }"""u8];
        Assert.Equal(expected, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("a\"b\\c\r\n", """a\"b\\c\r\n""")]
    [InlineData("<&>'+ 日本", "<&>'+ 日本")]
    public void NameIsReadBack(string name, string expected)
    {
        using var temp = new TempDirectory();

        Assert.Null(SelectionWriter.Write(temp.Path, name));

        Assert.Contains($"\"selectedConnection\": \"{expected}\"", File.ReadAllText(temp.Combine(ConfigurationKeys.UserFileName)), StringComparison.Ordinal);
        Assert.Equal(name, ConfigurationResolver.Resolve(temp.Path).Settings?.SelectedConnection);
    }

    [Fact]
    public void SameSelectionIsNotWritten()
    {
        using var temp = new TempDirectory();
        var path = temp.Write(ConfigurationKeys.UserFileName, """{ "selectedConnection": "dev" }""");
        var time = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, time);

        Assert.Null(SelectionWriter.Write(temp.Path, "dev"));

        Assert.Equal(time, File.GetLastWriteTimeUtc(path));
    }

    [Theory]
    [InlineData("{\n  \"maxRows\": 1", 2, "The configuration file is not valid JSON.")]
    [InlineData("[]", 1, "The configuration file must contain a JSON object.")]
    public void InvalidFileIsKept(string content, int line, string message)
    {
        using var temp = new TempDirectory();
        var path = temp.Write(ConfigurationKeys.UserFileName, content);

        var error = SelectionWriter.Write(temp.Path, "dev");

        Assert.Equal(new ConfigurationError(path, line, message), error);
        Assert.Equal(content, File.ReadAllText(path));
    }

    [Fact]
    public void ReadOnlyFileIsReported()
    {
        using var temp = new TempDirectory();
        var path = temp.Write(ConfigurationKeys.UserFileName, "{}");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        var error = SelectionWriter.Write(temp.Path, "dev");

        File.SetAttributes(path, FileAttributes.Normal);
        Assert.Equal(path, error?.Path);
        Assert.Null(error?.Line);
        Assert.Equal("{}", File.ReadAllText(path));
    }
}
