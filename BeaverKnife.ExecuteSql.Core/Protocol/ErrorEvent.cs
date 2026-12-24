namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record ErrorEvent(string? Code, string Text) : ExecutionEvent
{
    public const string ProtocolCode = "protocol";

    public int? Line { get; init; }

    public int? Column { get; init; }

    public int? Protocol { get; init; }
}
