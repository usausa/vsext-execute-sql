namespace BeaverKnife.ExecuteSql.Tools.Output;

internal static class OutputFactory
{
    public static IExecutionOutput Create(string format, Stream stream, MessageWriter messages) => format switch
    {
        OutputFormats.Csv => new DelimitedOutput(OutputWriter.Create(stream), messages, ','),
        OutputFormats.Tsv => new DelimitedOutput(OutputWriter.Create(stream), messages, '\t'),
        OutputFormats.Json => new JsonOutput(stream),
        OutputFormats.Ndjson => new NdjsonOutput(stream),
        _ => new TableOutput(OutputWriter.Create(stream), messages)
    };
}
