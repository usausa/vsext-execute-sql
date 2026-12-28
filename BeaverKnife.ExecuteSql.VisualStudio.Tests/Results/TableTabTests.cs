namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Xml.Linq;

using BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class TableTabTests
{
    [Fact]
    public void AllRowsAreWrittenAsText()
    {
        var tab = CreateTab(["id", "a\tb"], ["1", null]);
        tab.IsReady = true;
        tab.AddRows([["2", string.Empty], ["3", "x\r\ny"], ["4", "日本"]]);

        Assert.Equal("id\t\"a\tb\"\r\n1\t\r\n2\t\"\"\r\n3\t\"x\r\ny\"\r\n4\t日本\r\n", tab.CreateText());
    }

    [Fact]
    public void LayoutHasNoNames()
    {
        var tab = CreateTab(["{Binding}<\"&\u0001"], ["x"]);

        var layout = XDocument.Parse(tab.Layout!.Xaml);
        Assert.Single(layout.Descendants(), static x => x.Name.LocalName == "DataGridTextColumn");
        Assert.DoesNotContain("<\"&", tab.Layout.Xaml, StringComparison.Ordinal);
        Assert.Equal("{Binding}<\"&\u0001", tab.Columns[0].Name);
    }

    [Fact]
    public void NumbersAreAlignedRight()
    {
        var tab = new TableTab(
            "Result 1",
            [new TableColumn(new ResultColumn("a", "INTEGER", ColumnKind.Number, null)), new TableColumn(new ResultColumn("b", string.Empty, ColumnKind.Text, null))],
            []);

        var alignments = XDocument.Parse(tab.Layout!.Xaml).Descendants().Where(static x => (string?)x.Attribute("Property") == "TextAlignment").Select(static x => (string?)x.Attribute("Value"));
        Assert.Equal(["Right", "Left"], alignments);
        Assert.Equal(["INTEGER", null], tab.Columns.Select(static x => x.Type));
    }

    private static TableTab CreateTab(IEnumerable<string> names, params string?[][] rows) =>
        new("Result 1", names.Select(static x => new TableColumn(new ResultColumn(x, "TEXT", ColumnKind.Text, null))).ToArray(), rows);
}
