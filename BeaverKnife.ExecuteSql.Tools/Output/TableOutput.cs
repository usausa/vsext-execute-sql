namespace BeaverKnife.ExecuteSql.Tools.Output;

using BeaverKnife.ExecuteSql.Core.Protocol;

internal sealed class TableOutput : IExecutionOutput
{
    private readonly TextWriter writer;

    private readonly MessageWriter messages;

    private readonly List<string[]> rows = [];

    private TableColumn[] columns = [];

    private int[] positions = [];

    public TableOutput(TextWriter writer, MessageWriter messages)
    {
        this.writer = writer;
        this.messages = messages;
    }

    public bool CanRestart { get; private set; } = true;

    public void Dispose()
    {
        writer.Dispose();
    }

    public void Write(ExecutionEvent value)
    {
        switch (value)
        {
            case ResultSetEvent resultSet:
                CanRestart = false;
                StartTable(resultSet.Columns);
                break;
            case RowsEvent x:
                AddRows(x.Rows);
                break;
            case ResultSetEndEvent resultSetEnd:
                WriteTable(RowCountText.Format(resultSetEnd));
                WriteEnd();
                break;
            case PlanEvent plan:
                CanRestart = false;
                WritePlan(plan);
                break;
            default:
                messages.Write(value);
                break;
        }
    }

    private void StartTable(IReadOnlyList<ResultColumn> resultColumns)
    {
        columns = resultColumns.Select(static x => new TableColumn(x)).ToArray();
        positions = new int[columns.Length];
    }

    private void AddRows(IReadOnlyList<string?[]> values)
    {
        if (columns.Length > 0)
        {
            rows.AddRange(values.Select(CreateRow));
        }
    }

    private string[] CreateRow(string?[] values)
    {
        var row = new string[values.Length];
        for (var i = 0; i < row.Length; i++)
        {
            row[i] = columns[i].Add(values[i]);
        }

        return row;
    }

    private void WriteTable(string summary)
    {
        WriteNames();
        writer.WriteLine($"-{String.Join("-+-", columns.Select(static x => new string('-', x.Width)))}-");
        foreach (var row in rows)
        {
            WriteRow(row);
        }

        writer.WriteLine(summary);
    }

    private void WriteEnd()
    {
        rows.Clear();
        writer.WriteLine();
        writer.Flush();
    }

    private void WritePlan(PlanEvent plan)
    {
        var (planColumns, planRows) = PlanTable.Create(plan.Statement.Root);
        writer.WriteLine(PlanText.FormatTitle(plan.Statement));
        StartTable(planColumns);
        AddRows(planRows);
        WriteTable(PlanText.FormatSummary(plan));
        foreach (var line in PlanText.GetNotes(plan.Statement))
        {
            writer.WriteLine(TableText.Escape(line));
        }

        WriteEnd();
    }

    private void WriteNames()
    {
        var names = columns.Select(static x => x.Name.Split(TableText.LineBreak)).ToArray();
        for (var i = 0; i < names.Select(static x => x.Length).DefaultIfEmpty().Max(); i++)
        {
            for (var j = 0; j < names.Length; j++)
            {
                var line = names[j].ElementAtOrDefault(i) ?? string.Empty;
                var space = columns[j].Width - TextWidth.Measure(line);
                WriteSeparator(j);
                WriteSpaces(space / 2);
                writer.Write(line);
                WriteSpaces(space - (space / 2));
                writer.Write(i < names[j].Length - 1 ? '+' : ' ');
            }

            writer.WriteLine();
        }
    }

    private void WriteRow(string[] row)
    {
        Array.Clear(positions);
        bool isContinued;
        do
        {
            isContinued = false;
            for (var i = 0; i < row.Length; i++)
            {
                WriteSeparator(i);
                isContinued |= WriteLine(row[i], i);
            }

            writer.WriteLine();
        }
        while (isContinued);
    }

    private bool WriteLine(string text, int index)
    {
        var column = columns[index];
        var isLast = index == columns.Length - 1;
        if (positions[index] > text.Length)
        {
            WriteSpaces(isLast ? 0 : column.Width + 1);
            return false;
        }

        var line = text.AsSpan(positions[index]);
        var length = line.IndexOf(TableText.LineBreak);
        var isContinued = length >= 0;
        line = isContinued ? line[..length] : line;
        positions[index] += line.Length + 1;
        var space = column.Width - TextWidth.Measure(line);
        WriteSpaces(column.IsNumber ? space : 0);
        writer.Write(line);
        WriteSpaces(column.IsNumber || (isLast && !isContinued) ? 0 : space);
        writer.Write(isContinued ? "+" : isLast ? string.Empty : " ");
        return isContinued;
    }

    private void WriteSeparator(int index)
    {
        writer.Write(index == 0 ? " " : "| ");
    }

    private void WriteSpaces(int count)
    {
        for (var i = 0; i < count; i++)
        {
            writer.Write(' ');
        }
    }
}
