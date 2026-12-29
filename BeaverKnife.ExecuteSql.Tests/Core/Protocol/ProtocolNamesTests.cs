namespace BeaverKnife.ExecuteSql.Core.Protocol;

public sealed class ProtocolNamesTests
{
    [Fact]
    public void EveryValueHasName()
    {
        AssertNames(ProtocolNames.PlanModes);
        AssertNames(ProtocolNames.PlanKinds);
        AssertNames(ProtocolNames.ConfirmModes);
        AssertNames(ProtocolNames.ConfirmReasons);
        AssertNames(ProtocolNames.ColumnKinds);
        AssertNames(ProtocolNames.MessageSeverities);
        AssertNames(ProtocolNames.ExecutionStatuses);
    }

    private static void AssertNames<T>(NameTable<T> names)
        where T : struct, Enum
    {
        Assert.Equal(Enum.GetValues<T>(), names.Names.Select(x => names.Find(x)!.Value));
        Assert.Equal(names.Names, Enum.GetValues<T>().Select(names.GetName));
    }
}
