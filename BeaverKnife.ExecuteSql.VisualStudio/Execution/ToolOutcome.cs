namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

internal sealed record ToolOutcome(int ExitCode, string ErrorOutput, bool IsTerminated = false);
