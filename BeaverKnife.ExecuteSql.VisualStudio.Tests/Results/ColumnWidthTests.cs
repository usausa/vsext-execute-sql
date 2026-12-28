namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

public sealed class ColumnWidthTests
{
    [Fact]
    public void WidestTextDecides()
    {
        var name = ColumnWidth.Calculate("customer_name", ["a"]);
        var value = ColumnWidth.Calculate("a", ["b", "customer_name", null]);

        Assert.Equal(name, value);
        Assert.True(name > ColumnWidth.Calculate("customer", ["a"]));
        Assert.True(ColumnWidth.Calculate("a", ["日本語日本語"]) > ColumnWidth.Calculate("a", ["ｱｲｳｱｲｳ"]));
    }

    [Fact]
    public void OnlyFirstLineIsMeasured()
    {
        Assert.Equal(ColumnWidth.Calculate("a", ["12345678901234567890"]), ColumnWidth.Calculate("a", ["12345678901234567890\r\n1234567890123456789012345678901234567890"]));
    }

    [Fact]
    public void WidthIsLimited()
    {
        Assert.Equal(48, ColumnWidth.Calculate(string.Empty, []));
        Assert.Equal(400, ColumnWidth.Calculate("a", [new string('x', 100_000)]));
    }
}
