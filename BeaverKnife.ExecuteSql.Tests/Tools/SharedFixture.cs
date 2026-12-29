namespace BeaverKnife.ExecuteSql.Tools;

internal static class SharedFixture
{
    public static async Task<T> GetAsync<T>()
        where T : class, new() =>
        (await TestContext.Current.GetFixture<T>().ConfigureAwait(true))!;
}
