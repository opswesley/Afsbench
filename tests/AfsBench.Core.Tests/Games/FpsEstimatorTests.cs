using AfsBench.Core.Games;

namespace AfsBench.Core.Tests.Games;

public sealed class FpsEstimatorTests
{
    [Theory]
    [InlineData("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", 45)]
    [InlineData("Intel(R) Xeon(R) CPU E5-2670 0 @ 2.60GHz", 26)]
    [InlineData("Intel(R) Core(TM) i7-3770K CPU @ 3.50GHz", 42)]
    [InlineData("AMD Ryzen 5 5600X 6-Core Processor", 76)]
    public void Cpu_LongestKeyWins(string name, double index) => Assert.Equal(index, FpsEstimator.CpuPerf(name));

    [Theory]
    [InlineData("NVIDIA GeForce RTX 5060", 85)]
    [InlineData("AMD Radeon RX 5500 XT", 32)]
    [InlineData("Radeon RX 5500", 28)] // não pode virar RX 550
    [InlineData("Radeon RX 580 Series", 32)]
    [InlineData("NVIDIA GeForce GT 710", 2.5)]
    [InlineData("AMD Radeon (TM) RX 540", 8)]
    public void Gpu_OldCardsAreKnown(string name, double index) => Assert.Equal(index, FpsEstimator.GpuPerf(name));

    [Fact]
    public void UnknownParts_UseTheAfsBenchBenchmarks()
    {
        var cpu = FpsEstimator.CpuIndex("Processador Misterioso", 142);
        Assert.Equal(45, cpu.Value, 3);
        Assert.Contains("benchmark", cpu.Source);
        Assert.Contains("palpite", FpsEstimator.GpuIndex(null, null).Source);
    }

    [Fact]
    public void XeonWithRtx5060_ProcessorLimits_AndCompetitiveGamesShowIt()
    {
        var (ratio, text) = FpsEstimator.Balance(85, 45);
        Assert.True(ratio > 1.8);
        Assert.Contains("processador vai limitar", text);
        var cs2 = FpsEstimator.Games.First(g => g.Name == "Counter-Strike 2");
        Assert.Equal(FpsLimiter.Cpu, FpsEstimator.Estimate(cs2, 85, 45, "1920x1080", "Alto", "Desligado").Limiter);
        var elden = FpsEstimator.Games.First(g => g.Name == "Elden Ring");
        Assert.Equal(FpsLimiter.Engine, FpsEstimator.Estimate(elden, 85, 45, "1920x1080", "Alto", "Desligado").Limiter);
    }

    [Fact]
    public void BalanceBar_MiddleIsBalanced() => Assert.Equal(0.5, FpsEstimator.BalancePosition(1), 3);

    [Fact]
    public void UserCap_LimitsTheEstimate()
    {
        var lol = FpsEstimator.Games.First(g => g.Name == "League of Legends");
        var e = FpsEstimator.Estimate(lol, 85, 45, "1920x1080", "Alto", "Desligado", 120);
        Assert.Equal(120, e.Avg);
        Assert.Equal(FpsLimiter.UserCap, e.Limiter);
    }

    [Theory]
    [InlineData("Intel(R) Core(TM) i7-7700 CPU @ 3.60GHz", null)]
    [InlineData("Intel(R) Core(TM) i5-7600 CPU @ 3.50GHz", null)]
    [InlineData("AMD Ryzen 7 7700 8-Core Processor", "7700")]
    [InlineData("AMD Ryzen 5 7600 6-Core Processor", "7600")]
    [InlineData("AMD Ryzen 9 7900X3D 12-Core Processor", "7900X3D")]
    [InlineData("Intel(R) Core(TM) i5-12400F", "12400")]
    [InlineData("Intel(R) Core(TM) i5-12600 ", null)]
    [InlineData("Intel(R) Core(TM) i7-7700K CPU @ 4.20GHz", "7700K")]
    public void CpuKey_NaoMisturaIntelComRyzen(string name, string? key) => Assert.Equal(key, FpsEstimator.CpuKey(name));

    [Fact]
    public void CpuPerf_7900X3D_FicaEntre7800X3DE7950X3D()
    {
        var v = FpsEstimator.CpuPerf("AMD Ryzen 9 7900X3D 12-Core Processor");
        Assert.InRange(v!.Value, 126, 128);
    }

    [Fact]
    public void Catalog_EveryEntryHasValidParametersAndUniqueNames()
    {
        var games = FpsEstimator.Games;
        Assert.Equal(games.Count, games.Select(g => g.Name.ToLowerInvariant()).Distinct().Count());
        Assert.All(games, g =>
        {
            Assert.True(g.GpuRef > 0 && g.CpuCap > 0, g.Name);
            Assert.True(g.EngineCap >= 0, g.Name);
            Assert.False(string.IsNullOrWhiteSpace(g.Genre), g.Name);
            Assert.InRange(g.Year, 2005, 2027);
            Assert.True(g.Name.Length <= 42, $"{g.Name} é longo demais para a linha da tela");
        });
    }

    [Fact]
    public void Catalog_IsOrderedByYearNewestFirst_AndHasTheRecentGroups()
    {
        var years = FpsEstimator.Games.Select(g => g.Year).ToList();
        Assert.Equal(years.OrderByDescending(y => y), years);
        Assert.True(years.Count(y => y == 2026) >= 10);
        Assert.True(years.Count(y => y == 2027) >= 2);
        Assert.InRange(FpsEstimator.Games.Count(g => g.Year >= 2025), 15, 60);
    }

    [Fact]
    public void Catalog_HasCurrentFootballTitlesAndNoFifa25()
    {
        Assert.Contains(FpsEstimator.Games, g => g.Name == "EA SPORTS FC 26");
        Assert.Contains(FpsEstimator.Games, g => g.Name == "EA SPORTS FC 27");
        Assert.DoesNotContain(FpsEstimator.Games, g => g.Name.Contains("FIFA", StringComparison.OrdinalIgnoreCase) || g.Name.Contains("FC 25"));
    }

    [Theory]
    [InlineData("EA Sports FC 25", "EA SPORTS FC 26")]
    [InlineData("EA SPORTS FC 24", "EA SPORTS FC 26")]
    [InlineData("FIFA 23", "EA SPORTS FC 26")]
    [InlineData("EA SPORTS FC 27", "EA SPORTS FC 27")]
    [InlineData("Call of Duty: Black Ops 7", "Call of Duty: Black Ops 7")]
    [InlineData("Call of Duty: Black Ops 6", "Call of Duty: Black Ops 6")]
    public void Find_OldSavedNamesStillResolve(string played, string expected) => Assert.Equal(expected, FpsEstimator.Find(played)?.Name);

    [Fact]
    public void Catalog_Gta6IsFlaggedAsEstimateWithoutOfficialRequirements()
    {
        var gta = FpsEstimator.Games.Single(g => g.Name == "GTA VI");
        Assert.True(gta.Estimated);
        Assert.All(FpsEstimator.Games.Where(g => g != gta), g => Assert.False(g.Estimated, g.Name));
    }
}

