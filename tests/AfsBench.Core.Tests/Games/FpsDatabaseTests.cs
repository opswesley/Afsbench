using AfsBench.Core.Games;
using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;

namespace AfsBench.Core.Tests.Games;

public sealed class FpsDatabaseTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);
    private readonly AppPaths paths = new(Path.Combine(Path.GetTempPath(), "afsbench-fpsdb", Guid.NewGuid().ToString("N")));

    public void Dispose() { if (Directory.Exists(paths.Root)) Directory.Delete(paths.Root, true); }

    private static GameSessionRecord S(string id, string game, double avg) => new(id, new GameInfo("x", game, 1920, 1080, 60),
        "NVIDIA GeForce RTX 5060", "Intel Xeon E5-2667 v4", T0, T0.AddMinutes(10), new FpsSummary(avg * 0.7, avg, avg * 1.5, avg * 0.8, avg * 0.6, TimeSpan.FromMinutes(10)), []);

    private static ResultBundle B(params GameSessionRecord[] s) => ResultBundle.Create("PC de teste", T0, null, [], [], s, []);

    [Fact]
    public void Import_AddsOnlyNewSessions()
    {
        var db = new FpsDatabase(paths);
        Assert.Equal(2, db.Import(B(S("a", "Fortnite", 100), S("b", "CS2", 200)), []));
        Assert.Equal(1, db.Import(B(S("a", "Fortnite", 100), S("c", "Dota 2", 150)), []));
        Assert.Equal(0, db.Import(B(S("d", "GTA V", 90)), ["d"])); // já está no histórico deste PC
        Assert.Equal(3, db.Load().Count);
    }

    [Fact]
    public void IdFromAnotherFile_CannotEscapeTheFolder()
    {
        var db = new FpsDatabase(paths);
        db.Import(B(S(@"..\..\Windows\evil", "Fortnite", 100)), []);
        Assert.Single(Directory.GetFiles(db.Dir));
        Assert.DoesNotContain("..", Directory.GetFiles(db.Dir)[0].Replace(db.Dir, ""));
        Assert.Equal("Windows_evil", FpsDatabase.SafeId(@"..\..\Windows\evil").Trim('_'));
    }

    [Fact]
    public void ImpossibleFps_IsRefused() => Assert.Equal(0, new FpsDatabase(paths).Import(B(S("z", "Fortnite", 999_999)), []));

    [Fact]
    public void SamePart_ByTableKeyOrName()
    {
        Assert.True(FpsEstimator.SamePart("Intel Xeon E5-2667 v4", "Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", FpsEstimator.CpuKey));
        Assert.False(FpsEstimator.SamePart("Intel Xeon E5-2667 v4", "Intel Xeon E5-2680 v4", FpsEstimator.CpuKey));
        Assert.True(FpsEstimator.SamePart("NVIDIA GeForce RTX 5060", "RTX 5060", FpsEstimator.GpuKey));
        Assert.False(FpsEstimator.SamePart(null, "RTX 5060", FpsEstimator.GpuKey));
    }
}
