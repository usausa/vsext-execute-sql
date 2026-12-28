namespace BeaverKnife.ExecuteSql.Core.Protocol;

public static class ConfirmReasonExtensions
{
    public static string? GetDescription(this ConfirmReason reason) => reason switch
    {
        ConfirmReason.WithoutWhere => "There is an UPDATE or DELETE without WHERE.",
        ConfirmReason.Refused => "The database refused to execute it as read-only.",
        _ => null
    };
}
