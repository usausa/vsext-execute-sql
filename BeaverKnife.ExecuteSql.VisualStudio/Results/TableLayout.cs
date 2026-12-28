namespace BeaverKnife.ExecuteSql.VisualStudio.Results;

using System.Globalization;
using System.Text;

internal static class TableLayout
{
    public const string NullText = "NULL";

    private const string Start =
        """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <DataGrid Style="{DynamicResource ResultGrid}" RowHeight="{Binding ActualHeight, ElementName=StatusBar}" ItemsSource="{Binding Rows}">
            <DataGrid.Columns>
        """;

    private const string End =
        """
            </DataGrid.Columns>
          </DataGrid>
        </DataTemplate>
        """;

    public static string Create(IReadOnlyList<TableColumn> columns, IReadOnlyList<int> widths)
    {
        var xaml = new StringBuilder(Start);
        for (var i = 0; i < columns.Count; i++)
        {
            AppendColumn(xaml, i, widths[i], columns[i].IsNumber ? "Right" : "Left");
        }

        return xaml.Append(End).ToString();
    }

    private static void AppendColumn(StringBuilder xaml, int index, int width, string alignment)
    {
        xaml.Append(
            CultureInfo.InvariantCulture,
            $$$"""
                <DataGridTextColumn Header="{{{index}}}" Width="{{{width}}}" Binding="{Binding Cells[{{{index}}}], TargetNullValue={{{NullText}}}}" ClipboardContentBinding="{Binding Cells[{{{index}}}]}">
                  <DataGridTextColumn.HeaderTemplate>
                    <DataTemplate>
                      <TextBlock DataContext="{Binding DataContext.Columns[{{{index}}}], RelativeSource={RelativeSource AncestorType=DataGrid}}" Text="{Binding Name}" ToolTip="{Binding Type}" />
                    </DataTemplate>
                  </DataGridTextColumn.HeaderTemplate>
                  <DataGridTextColumn.ElementStyle>
                    <Style TargetType="TextBlock">
                      <Setter Property="Margin" Value="6,1" />
                      <Setter Property="TextAlignment" Value="{{{alignment}}}" />
                      <Setter Property="TextTrimming" Value="CharacterEllipsis" />
                      <Style.Triggers>
                        <DataTrigger Binding="{Binding Cells[{{{index}}}]}" Value="{x:Null}">
                          <Setter Property="Opacity" Value="0.6" />
                          <Setter Property="FontStyle" Value="Italic" />
                        </DataTrigger>
                      </Style.Triggers>
                    </Style>
                  </DataGridTextColumn.ElementStyle>
                </DataGridTextColumn>
            """);
    }
}
