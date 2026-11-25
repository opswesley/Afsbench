using AfsBench.Core.Storage;
using AfsBench.Core.Testing;

namespace AfsBench.Core.Tests.Testing;

public sealed class MemoryCheckStoreTests : IDisposable
{
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-memcheck", Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    [Fact]
    public void Empty_IsNull() => Assert.Null(new MemoryCheckStore(paths).Load());

    [Fact]
    public void Save_ThenLoad_KeepsTheLastOne()
    {
        var store = new MemoryCheckStore(paths);
        var first = new MemoryCheckRecord(new DateTimeOffset(2026, 11, 10, 20, 0, 0, TimeSpan.FromHours(-3)), 1, 0, 18L << 30, TimeSpan.FromMinutes(20));
        var last = new MemoryCheckRecord(new DateTimeOffset(2026, 11, 15, 21, 30, 0, TimeSpan.FromHours(-3)), 3, 0, 18L << 30, TimeSpan.FromMinutes(41));
        store.Save(first);
        store.Save(last);
        Assert.Equal(last, store.Load());
    }

    // Arquivo mexido à mão ou de outra versão: valores impossíveis não aparecem na tela.
    [Theory]
    [InlineData(0, 0, 10)]
    [InlineData(6, 0, 10)]
    [InlineData(3, -1, 10)]
    [InlineData(3, 0, -10)]
    public void Load_ValoresImpossiveis_IsNull(int passes, long errors, int minutes)
    {
        var store = new MemoryCheckStore(paths);
        store.Save(new MemoryCheckRecord(DateTimeOffset.Now, passes, errors, 18L << 30, TimeSpan.FromMinutes(minutes)));
        Assert.Null(store.Load());
    }
}
