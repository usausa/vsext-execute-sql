namespace BeaverKnife.ExecuteSql.VisualStudio.Execution;

using BeaverKnife.ExecuteSql.VisualStudio.Documents;

internal sealed record ExecutionError(string Text, FileLocation? Location = null, ErrorAction Action = ErrorAction.None);
