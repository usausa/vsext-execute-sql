namespace BeaverKnife.ExecuteSql.Tools;

using System.Buffers;
using System.Text;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed record RequestResult(int ExitCode, IReadOnlyList<ExecutionEvent> Events)
{
    public IEnumerable<string> Body => MergeRows(Events.Where(static x => x is not (StartEvent or EndEvent))).Select(ToLine);

    private static List<ExecutionEvent> MergeRows(IEnumerable<ExecutionEvent> events)
    {
        var merged = new List<ExecutionEvent>();
        foreach (var value in events)
        {
            if ((value is RowsEvent rows) && (merged is [.., RowsEvent last]))
            {
                merged[^1] = last with
                {
                    Rows = [.. last.Rows, .. rows.Rows],
                    Cut = [.. last.Cut, .. rows.Cut.Select(x => x with { Row = x.Row + last.Rows.Count })]
                };
            }
            else
            {
                merged.Add(value);
            }
        }

        return merged;
    }

    private static string ToLine(ExecutionEvent value)
    {
        var buffer = new ArrayBufferWriter<byte>();
        EventWriter.Write(buffer, value);
        return Encoding.UTF8.GetString(buffer.WrittenSpan).TrimEnd('\n');
    }
}
