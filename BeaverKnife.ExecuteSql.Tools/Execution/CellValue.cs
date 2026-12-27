namespace BeaverKnife.ExecuteSql.Tools.Execution;

public readonly record struct CellValue(string? Text, long Length)
{
    public bool IsCut => Text?.Length < Length;
}
