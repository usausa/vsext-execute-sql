namespace BeaverKnife.ExecuteSql.Tools.Execution;

using BeaverKnife.ExecuteSql.Core.Protocol;
using BeaverKnife.ExecuteSql.Core.Syntax;

public sealed record ExecutionUnit(string Source, int Start, int End)
{
    public required int CodeStart { get; init; }

    public string Keyword { get; init; } = string.Empty;

    public int Count { get; init; } = 1;

    public string Text => Source[Start..End];

    public string Code => Source[CodeStart..End].TrimEnd(';').TrimEnd();

    public ErrorEvent CreateError(string? code, string text) => CreateError(Source, CodeStart, code, text);

    public ErrorEvent CreateError(string? code, string text, int offset) => CreateError(Source, Start + offset, code, text);

    internal static ErrorEvent CreateError(string source, int offset, string? code, string text)
    {
        var (line, column) = TextPosition.ToLineColumn(source, offset);
        return new ErrorEvent(code, text) { Line = line, Column = column };
    }
}
