namespace BeaverKnife.ExecuteSql.Tools.Execution;

public sealed class ConnectionException : Exception
{
    public ConnectionException(string? code, string message, Exception? innerException)
        : base(message, innerException)
    {
        Code = code;
    }

    public string? Code { get; }
}
