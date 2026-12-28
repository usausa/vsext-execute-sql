namespace BeaverKnife.ExecuteSql.VisualStudio.Documents;

using TextRange = Microsoft.VisualStudio.RpcContracts.Utilities.Range;

internal sealed record DocumentText(string Path, string Text, IReadOnlyList<int> LineOffsets)
{
    public (int Offset, int Length) GetSpan(TextRange range)
    {
        var start = LineOffsets[range.StartLine] + range.StartColumn;
        var end = LineOffsets[range.EndLine] + range.EndColumn;
        return (start, end - start);
    }
}
