namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed record StartEvent(int Id, int Protocol, string Tool, string Server) : ExecutionEvent;
