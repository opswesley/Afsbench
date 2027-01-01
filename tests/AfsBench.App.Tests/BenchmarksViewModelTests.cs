using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using Avalonia;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

/// <summary>Motor falso: devolve a nota pedida na hora e anota o que rodou (nada roda de verdade).</summary>
internal sealed class FakeBenchEngine(Func<double> score) : IBenchmarkEngine
{
    public string? Prepare(CancellationToken ct) => null;
    public BenchmarkPass RunPass(TimeSpan duration, CancellationToken ct) => new(score());
    public void Dispose() { }
}

/// <summary>O histórico de benchmarks do PC do Lucas (Ryzen 7 5700X, RTX 5060, 24 GB DDR4 a 2400, SSD Gigabyte em C:).</summary>
internal static class BenchSamples
{
    internal static readonly DateTimeOffset T0 = new(2026, 11, 1, 21, 0, 0, TimeSpan.FromHours(-3));

    internal static readonly IReadOnlyList<DriveChoice> Drives =
        [new(@"C:\", "C: Sistema"), new(@"D:\", "D: Externo (removível)"), new(@"Z:\", "Z: Jogos")];

    internal static BenchmarkResult Result(BenchmarkDefinition d, int day, double? score, string? config = null, double? cpuMax = 78,
        double? gpuMax = null, string outcome = "Concluido", string? reason = null, IReadOnlyDictionary<string, double>? details = null) =>
        new($"{T0.AddDays(day):yyyy-MM-dd_HHmmss}_{d.Id}", d.Id, d.Name, config ?? d.Config, T0.AddDays(day), T0.AddDays(day).AddMinutes(2),
            outcome, reason, score is { } s ? [s, s, s] : [], score, score is null ? null : 1.2, cpuMax, gpuMax, details,
            "Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", gpuMax is null ? null : "NVIDIA GeForce RTX 5060");

    internal static string DiskOn(string drive, string size = "1 GB") =>
        $"{BenchmarksViewModel.DiskConfig(new DiskSizeChoice(0, size))} · unidade {drive}";

    /// <summary>As notas de verdade que o Lucas tirou nas últimas semanas.</summary>
    internal static void Seed(BenchmarkStore store)
    {
        var day = 0;
        foreach (var s in new[] { 2410.0, 2490, 2470, 2558 })
            store.Save(Result(BenchmarkCatalog.CpuMulti, day++, s, cpuMax: 81));
        foreach (var s in new[] { 214.0, 216, 218 })
            store.Save(Result(BenchmarkCatalog.CpuSingle, day++, s));
        foreach (var s in new[] { 138.0, 142 })
            store.Save(Result(BenchmarkCatalog.CpuGame, day++, s));
        foreach (var s in new[] { 4100.0, 4190, 4258 })
            store.Save(Result(BenchmarkCatalog.GpuScene, day++, s, cpuMax: null, gpuMax: 71));
        store.Save(Result(BenchmarkCatalog.GpuRt, day++, 1005, cpuMax: null, gpuMax: 72));
        foreach (var s in new[] { 470.0, 452, 448 })
            store.Save(Result(BenchmarkCatalog.Disk, day++, s, DiskOn("C: Sistema"), cpuMax: null));
        store.Save(Result(BenchmarkCatalog.RamBandwidth, day++, 38.1, cpuMax: null));
        store.Save(Result(BenchmarkCatalog.RamBandwidth, day++, 41.24, cpuMax: null));
        store.Save(Result(BenchmarkCatalog.RamLatency, day++, 91.0, cpuMax: null));
        store.Save(Result(BenchmarkCatalog.RamLatency, day++, 78.9, cpuMax: null));
        store.Save(Result(BenchmarkCatalog.CpuStability, day++, 42, cpuMax: 81, details: new Dictionary<string, double>
        {
            [StabilityRunner.MinutesKey] = 42.3, [StabilityRunner.ErrorsKey] = 0,
        }));
        store.Save(Result(BenchmarkCatalog.GpuStability, day++, 18, cpuMax: null, gpuMax: 74, details: new Dictionary<string, double>
        {
            [StabilityRunner.MinutesKey] = 18.5, [StabilityRunner.ErrorsKey] = 0,
        }));
        store.Save(Result(BenchmarkCatalog.RamStability, day, 12, cpuMax: null, details: new Dictionary<string, double>
        {
            [StabilityRunner.MinutesKey] = 12, [StabilityRunner.ErrorsKey] = 0, [StabilityRunner.PassesKey] = 3,
        }));
    }

    internal static HardwareInventory Inventory() => MemoryViewModelTests.Inv() with
    {
        Cpus = [new CpuInfo("AMD Ryzen 7 5700X 8-Core Processor", "AuthenticAMD", 8, 16, 3200, 3600, 2048, 25600, "SOCKET 0", ["AVX2"])],
        Disks =
        [
            new DiskInfo("GIGABYTE GP-GSTFS31480GNTD", null, 480_103_981_056, "SSD", "SATA", "Saudável", 34, 9120, null),
            new DiskInfo("WDC WD5000LPVX USB Device", null, 500_107_862_016, null, "USB", null, null, null, null),
            new DiskInfo("ST2000DM008-2UB102", null, 2_000_398_934_016, "HDD", "SATA", "Saudável", 38, 21400, null),
        ],
    };

    internal static IReadOnlyList<DriveCard> Cards() =>
    [
        new("C:", "Sistema", "Interno", "NTFS", "GIGABYTE GP-GSTFS31480GNTD", 447L << 30, 197L << 30, false),
        new("D:", "Externo", "Externo (USB)", "NTFS", "WDC WD5000LPVX USB Device", 465L << 30, 31L << 30, true),
        new("Z:", "Jogos", "Interno", "NTFS", "ST2000DM008-2UB102", 1863L << 30, 612L << 30, false),
    ];
}

public sealed class BenchmarksViewModelTests : IDisposable
{
    private readonly TempPaths temp = new();
    private readonly BenchmarkStore store;
    private readonly List<(BenchmarkDefinition Def, string? Drive, long Mb)> ran = [];
    private bool gpuProtected;
    private bool busy;

    public BenchmarksViewModelTests() => store = new BenchmarkStore(temp.Paths);

    public void Dispose() => temp.Dispose();

    private BenchmarksViewModel Vm(BenchmarkRunner? runner = null, StabilityRunner? stability = null,
        Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>>? memoryCheck = null,
        Action<MemoryCheckRecord>? saveMemory = null, TimeProvider? clock = null, Action<string, Exception?>? log = null) =>
        new(runner ?? new BenchmarkRunner(new FakeTimeProvider()), store,
            (d, drive, mb) =>
            {
                lock (ran) ran.Add((d, drive, mb));
                return new FakeBenchEngine(() => d.Unit == "ns" ? 80 : 100);
            },
            () => new GuardLimits(87, 83), () => ("Xeon", "RTX 5060"), () => gpuProtected, () => busy, a => a(), BenchSamples.Drives)
        {
            Stability = stability,
            MemoryCheck = memoryCheck,
            SaveMemoryCheck = saveMemory,
            Inventory = BenchSamples.Inventory,
            Layout = () => MemoryViewModelTests.Layout4,
            DriveCards = BenchSamples.Cards,
            Time = clock ?? TimeProvider.System,
            Log = log,
        };

    [Fact]
    public void Pecas_NaOrdemDoModelo_ComOsTestesDeNotaEAEstabilidade()
    {
        var vm = Vm();
        Assert.Equal(["Processador", "Memória RAM", "Placa de vídeo", "Disco"], vm.Parts.Select(p => p.Name));
        Assert.Equal(["Todos os núcleos", "Um núcleo", "Processador em jogo", "Estabilidade"], vm.Parts[0].Rows.Select(r => r.ShortName));
        Assert.Equal(["Banda", "Latência", "Estabilidade"], vm.Parts[1].Rows.Select(r => r.ShortName));
        Assert.Equal(["Cena de jogo", "Ray tracing", "Estabilidade"], vm.Parts[2].Rows.Select(r => r.ShortName));
        Assert.Equal(["Leitura e escrita", "Carregamento de jogo"], vm.Parts[3].Rows.Select(r => r.ShortName));
        // "Rodar os N testes de nota" não conta a Estabilidade.
        Assert.Equal(["Rodar só os 3 testes de nota desta peça", "Rodar só os 2 testes de nota desta peça", "Rodar só os 2 testes de nota desta peça", "Rodar só os 2 testes de nota desta peça"],
            vm.Parts.Select(p => p.RunPartText));
        Assert.All(vm.Parts, p => Assert.DoesNotContain(p.Tests, r => r.IsStability));
        Assert.Equal("4 testes, cerca de 6 min + a estabilidade, que roda até você parar", vm.Parts[0].SummaryText);
        Assert.Equal("3 testes, cerca de 14 min", vm.Parts[1].SummaryText);
        Assert.Equal("Render 960x540, todas as threads, cerca de 2 min", vm.Parts[0].Rows[0].Config);
        Assert.Equal(["Iniciar", "Rodar (12 min)", "Iniciar"], vm.StabilityRows.Select(r => r.RunText));
        // Nenhum texto com travessão.
        Assert.All(vm.Parts.SelectMany(p => p.Rows), r => Assert.DoesNotContain("—", r.ShortName + r.Config + r.Description + r.RunText));
    }

    [Fact]
    public async Task RodarOsTestesDeNota_RodaSoOsDaPeca_SemAEstabilidade()
    {
        var vm = Vm();
        vm.SelectPartCommand.Execute(vm.Parts[1]);
        Assert.Equal("Rodar só os 2 testes de nota desta peça", vm.SelectedPart.RunPartText);

        await vm.RunPartCommand.ExecuteAsync(null);

        Assert.Equal([BenchmarkCatalog.RamBandwidth, BenchmarkCatalog.RamLatency], ran.Select(r => r.Def));
        Assert.Equal(["ram-banda-v1", "ram-latencia-v1"], store.LoadAll().Select(r => r.TestId).Order());
        Assert.False(vm.IsRunning);
        Assert.StartsWith("Rodaram 2 de 2 testes.", vm.Message);
        // Banda com uma casa.
        Assert.Equal(("100,0", "GB/s"), (vm.Parts[1].Rows[0].ScoreText, vm.Parts[1].Rows[0].UnitText));
        Assert.Equal("primeira vez", vm.Parts[1].Rows[0].ShortChange);
        Assert.Equal("1 vez", vm.Parts[1].Rows[0].CountText);
    }

    [Fact]
    public async Task RodarTodos_SoOsDeNota_EPulaAPlacaProtegida()
    {
        var vm = Vm();
        await vm.RunAllCommand.ExecuteAsync(null);
        Assert.Equal(BenchmarkCatalog.All, ran.Select(r => r.Def));
        Assert.DoesNotContain(ran, r => BenchmarkCatalog.IsStability(r.Def.Id));

        ran.Clear();
        gpuProtected = true;
        await vm.RunAllCommand.ExecuteAsync(null);
        Assert.Equal(7, ran.Count);
        Assert.DoesNotContain(ran, r => r.Def.UsesGpu);
        Assert.Contains("placa está protegida", vm.Message);
    }

    [Fact]
    public void Variacao_LatenciaMenorEMelhor_ECorCerta()
    {
        BenchSamples.Seed(store);
        var vm = Vm();
        var lat = vm.Rows.Single(r => r.Test == BenchmarkCatalog.RamLatency);
        // 91 ns para 78,9 ns: o número caiu 13%, e isso é melhorar (verde).
        Assert.Equal(("78,9", "ns", "-13% desde a última", "Melhor"), (lat.ScoreText, lat.UnitText, lat.ShortChange, lat.ChangeKind));
        var banda = vm.Rows.Single(r => r.Test == BenchmarkCatalog.RamBandwidth);
        Assert.Equal(("41,2", "+8% desde a última", "Melhor"), (banda.ScoreText, banda.ShortChange, banda.ChangeKind));
        var multi = vm.Rows.Single(r => r.Test == BenchmarkCatalog.CpuMulti);
        Assert.Equal(("2.558", "+4% desde a última", "Melhor", "4 vezes"), (multi.ScoreText, multi.ShortChange, multi.ChangeKind, multi.CountText));
        Assert.Equal([2410.0, 2490, 2470, 2558], multi.HistoryPoints);
        var disco = vm.Rows.Single(r => r.Test == BenchmarkCatalog.Disk);
        Assert.Equal(("448", "igual à última"), (disco.ScoreText, disco.ShortChange));

        // Piorou: vermelho e sinal de menos; na latência, subir é piorar.
        store.Save(BenchSamples.Result(BenchmarkCatalog.CpuMulti, 40, 2400));
        store.Save(BenchSamples.Result(BenchmarkCatalog.RamLatency, 41, 90));
        var vm2 = Vm();
        Assert.Equal(("-6% desde a última", "Pior"), (vm2.Rows[0].ShortChange, vm2.Rows[0].ChangeKind));
        var lat2 = vm2.Rows.Single(r => r.Test == BenchmarkCatalog.RamLatency);
        Assert.Equal(("+14% desde a última", "Pior"), (lat2.ShortChange, lat2.ChangeKind));
    }

    [Theory]
    [InlineData("ram-banda-v1", 41.24, "41,2")]
    [InlineData("ram-latencia-v1", 78.94, "78,9")]
    [InlineData("carregamento-v1", 6.26, "6,3")]
    [InlineData("cpu-render-multi-v1", 2558.4, "2.558")]
    public void Nota_UmaCasaNaMemoria(string id, double score, string text) => Assert.Equal(text, BenchmarksViewModel.Score(id, score));

    [Fact]
    public async Task Disco_SeletoresDeUnidadeEDeTamanho()
    {
        BenchSamples.Seed(store);
        store.Save(BenchSamples.Result(BenchmarkCatalog.Disk, 50, 96, BenchSamples.DiskOn("D: Externo (removível)"), cpuMax: null));
        var vm = Vm();
        var disco = vm.Rows.Single(r => r.Test == BenchmarkCatalog.Disk);
        vm.SelectPartCommand.Execute(vm.Parts[3]);
        Assert.True(vm.IsDiskPart);
        Assert.Equal(["C:", "D:", "Z:"], vm.Drives.Select(d => d.Letter));

        vm.SelectedDrive = vm.Drives[0];
        Assert.Equal("448", disco.ScoreText);
        Assert.Equal("C:, arquivo de 1 GB", vm.Parts[3].Spec.Single(s => s.Key == "Testando agora").Value);
        vm.SelectedDrive = vm.Drives[1];
        Assert.Equal("96", disco.ScoreText);
        vm.SelectedDrive = vm.Drives[2];
        Assert.Equal(("-", "ainda não rodou nesta unidade"), (disco.ScoreText, disco.UnitText));

        vm.DiskSize = vm.DiskSizes[2];
        Assert.Equal("Arquivo de 4 GB, sem cache do Windows, cerca de 2 min", disco.Config);
        Assert.Equal("Z:, arquivo de 4 GB", vm.Parts[3].Spec.Single(s => s.Key == "Testando agora").Value);

        await vm.RunCommand.ExecuteAsync(disco);
        Assert.Equal((BenchmarkCatalog.Disk, @"Z:\", 4096L), ran.Single());
        Assert.Contains(store.LoadAll(), r => r.Config == BenchmarkSamplesConfig("4 GB", "Z: Jogos"));
        Assert.Equal("100", disco.ScoreText);
    }

    private static string BenchmarkSamplesConfig(string size, string drive) => BenchSamples.DiskOn(drive, size);

    [Fact]
    public void Ficha_DoPcDoLucas()
    {
        BenchSamples.Seed(store);
        var vm = Vm();
        vm.RefreshParts();
        Assert.Equal("Ryzen 7 5700X", vm.Parts[0].Model.Replace("Intel ", ""));
        Assert.Equal(["8 núcleos, 16 threads", "3,2 GHz (até 3,6 GHz)", "AM4", "87 °C", "2.558 pontos"], vm.Parts[0].Spec.Select(s => s.Value));
        Assert.Equal("24 GB DDR4 a 2400", vm.Parts[1].Model);
        Assert.Equal(["3 de 8 GB (B1, C1, D1)", "2400 MT/s (aceitam 2667 e 3200)", "A1", "41,2 GB/s"], vm.Parts[1].Spec.Select(s => s.Value));
        Assert.Equal("RTX 5060, 8 GB", vm.Parts[2].Model);
        Assert.Equal("C: SSD, D: HD externo, Z: HD", vm.Parts[3].Model);
        Assert.Equal(("GIGABYTE", "C: sistema"), (vm.SsdBrand, vm.SsdCaption));
    }

    [Fact]
    public void Estabilidade_UltimaVez_NasLinhas()
    {
        BenchSamples.Seed(store);
        var vm = Vm();
        var cpu = vm.StabilityRows[0];
        Assert.Equal(("42 min sem problema", true), (cpu.BadgeText, cpu.BadgeOk));
        Assert.Equal("última vez: estável, máxima 81 °C, 0 erros", cpu.StabilitySub);
        Assert.Equal(42.3, cpu.Minutes);
        Assert.Equal(1, MilestoneBar.Reached(18.5));
        Assert.Equal(2, MilestoneBar.Reached(cpu.Minutes));
        var ram = vm.StabilityRows[1];
        Assert.Equal(("Aguentou", "0 erros em 1 vez"), (ram.BadgeText, ram.StabilityDetail));
        Assert.Equal("Nenhum erro em 3 passadas (12 min)", ram.StabilitySub);
        var gpu = vm.StabilityRows[2];
        Assert.Equal("última vez: o básico passou, máxima 74 °C, 0 erros", gpu.StabilitySub);
        // A Estabilidade não compara (não tem variação) e não entra na conta dos testes de nota.
        Assert.Null(cpu.ShortChange);
    }

    // ---- Estabilidade de verdade pelo motor de estresse (com cargas falsas) e as exclusões ----

    private readonly FakeTimeProvider time = new(new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero));
    private static readonly DateTimeOffset Inicio = new(2026, 11, 13, 20, 0, 0, TimeSpan.Zero);

    private async Task Alimentar(TestRunner runner, Task run, int minutos)
    {
        for (var i = 0; i <= minutos && !run.IsCompleted; i++)
        {
            runner.Feed(TestsViewModelTests.Leitura(Inicio.AddMinutes(i), 60 + i % 5, 55));
            for (var k = 0; k < 300 && runner.Pending > 0 && !run.IsCompleted; k++)
                await Task.Delay(2, TestContext.Current.CancellationToken);
            time.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private static async Task Esperar(Func<bool> cond)
    {
        for (var i = 0; i < 500 && !cond(); i++)
            await Task.Delay(5, TestContext.Current.CancellationToken);
        Assert.True(cond());
    }

    [Fact]
    public async Task Estabilidade_RodaComMarcos_EOsOutrosTestesEsperam()
    {
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
        var vm = Vm(stability: new StabilityRunner(runner));
        var ao = new TestsViewModel(runner, new SettingsStore(temp.Paths), () => null, a => a())
        {
            BusyElsewhere = () => vm.IsRunning,
        };
        int memoria = 0;
        var mem = new MemoryViewModel(MemoryViewModelTests.Inv, _ => Task.FromResult(new MemorySpeedResult(78.4, 41.2, 30.5, 35.1)),
            (_, _, _) => { memoria++; return Task.FromResult(new MemoryCheckResult(1, 1, 1, 0, [], false, TimeSpan.Zero)); }, a => a())
        {
            BenchmarkRunning = () => vm.IsRunning || runner.IsRunning,
        };
        var linha = vm.StabilityRows[0];

        var run = vm.RunCommand.ExecuteAsync(linha);
        Assert.True(vm.IsRunning && vm.IsStabilityRunning && linha.IsRunningNow);
        Assert.Equal("Parar", linha.RunText);
        Assert.False(vm.Rows[0].CanPress);
        await Alimentar(runner, run, 12);
        await Esperar(() => linha.Minutes >= 12);
        Assert.Equal("12 min sem problema", linha.BadgeText);
        Assert.Contains("o básico passou", linha.StabilitySub);
        Assert.Equal(1, MilestoneBar.Reached(linha.Minutes));

        // Testes ao vivo: não começa (sem exceção), mostra o porquê e não mexe nos quadros.
        Assert.False(ao.StartCommand.CanExecute(null));
        await ao.StartCommand.ExecuteAsync(null);
        Assert.False(ao.IsRunning);
        Assert.Equal("Parado", ao.StageText);
        Assert.Equal(TestsViewModel.StabilityRunningText, ao.LimitText);
        ao.Preview(TestsViewModelTests.Leitura(DateTimeOffset.Now, 70, 60));
        Assert.Null(ao.CpuTemp.Number);
        // Benchmark de nota e teste da memória também esperam.
        await vm.RunCommand.ExecuteAsync(vm.Rows[0]);
        Assert.Empty(ran);
        await mem.StartCheckCommand.ExecuteAsync(null);
        Assert.Equal(0, memoria);
        Assert.Equal(MemoryViewModel.BusyMessage, mem.CheckResultText);

        // Parar: grava "12 min sem problema" no histórico de benchmarks.
        vm.RunCommand.Execute(linha);
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(vm.IsRunning || runner.IsRunning || linha.IsRunningNow);
        var r = Assert.Single(store.LoadAll());
        Assert.Equal(("cpu-estabilidade-v1", "Concluido", 12.0), (r.TestId, r.Outcome, r.Score));
        Assert.Equal("12 min sem problema", linha.BadgeText);
        Assert.Equal("12 min sem problema.", vm.Message);
        Assert.True(vm.Rows[0].CanPress);
        // Livre de novo: o teste ao vivo pode começar.
        ao.RefreshBusy();
        Assert.True(ao.StartCommand.CanExecute(null));
    }

    [Fact]
    public async Task Fechamento_ParaAEstabilidade_EGravaUmaVez()
    {
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
        var vm = Vm(stability: new StabilityRunner(runner));
        var salvos = 0;
        vm.Finished += _ => salvos++;
        var run = vm.RunCommand.ExecuteAsync(vm.StabilityRows[0]);
        await Alimentar(runner, run, 5);

        vm.StopAndSave(TimeSpan.FromSeconds(5));
        Assert.Single(store.LoadAll());
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Single(store.LoadAll());
        Assert.Equal(1, salvos);
        Assert.Equal(5, store.LoadAll()[0].Score);
    }

    [Fact]
    public async Task Estabilidade_OcupadoEmOutroLugar_NaoComeca()
    {
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
        var vm = Vm(stability: new StabilityRunner(runner));
        busy = true;
        await vm.RunCommand.ExecuteAsync(vm.StabilityRows[0]);
        Assert.False(runner.IsRunning);
        Assert.Equal(BenchmarksViewModel.BusyMessage, vm.Message);

        // A placa protegida não roda a Estabilidade da placa.
        busy = false;
        gpuProtected = true;
        await vm.RunCommand.ExecuteAsync(vm.StabilityRows[2]);
        Assert.False(runner.IsRunning);
        Assert.Equal(BenchmarksViewModel.GpuProtectedMessage, vm.Message);
    }

    [Fact]
    public async Task Estabilidade_DaMemoria_UsaOTesteCompleto()
    {
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
        MemoryCheckRecord? ultimo = null;
        var passadas = 0;
        var vm = Vm(stability: new StabilityRunner(runner, time), memoryCheck: (p, progress, _) =>
        {
            passadas = p;
            progress.Report(new MemoryCheckProgress(1, p, "Bits andando", 0.4, 0, 18L << 30));
            return Task.FromResult(new MemoryCheckResult(18L << 30, p, p, 0, [], false, TimeSpan.FromMinutes(12)));
        }, saveMemory: r => ultimo = r);

        await vm.RunCommand.ExecuteAsync(vm.StabilityRows[1]);

        Assert.Equal(3, passadas);
        Assert.NotNull(ultimo);
        var linha = vm.StabilityRows[1];
        Assert.Equal(("Aguentou", "0 erros em 1 vez"), (linha.BadgeText, linha.StabilityDetail));
        Assert.Equal("ram-estabilidade-v1", Assert.Single(store.LoadAll()).TestId);
    }

    [Fact]
    public async Task TestesAoVivo_ComBenchmarkRodando_NaoComeca()
    {
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
        var ocupado = true;
        var ao = new TestsViewModel(runner, new SettingsStore(temp.Paths), () => null, a => a()) { BusyElsewhere = () => ocupado };
        ao.RefreshBusy();
        Assert.False(ao.StartCommand.CanExecute(null));
        Assert.Equal(TestsViewModel.BusyMessage, ao.LimitText);
        await ao.StartCommand.ExecuteAsync(null);
        Assert.False(runner.IsRunning);

        ocupado = false;
        ao.RefreshBusy();
        Assert.True(ao.StartCommand.CanExecute(null));
        Assert.DoesNotContain("benchmark", ao.LimitText);
    }

    /// <summary>Carga que demora para desligar: o Stop só volta quando <see cref="Gate"/> abre.</summary>
    private sealed class SlowStopCpuRam : ICpuRamLoad
    {
        public ManualResetEventSlim Gate { get; } = new();
        public bool Running { get; private set; }
        public long CpuErrors => 0;
        public long MemoryErrors => 0;
        public long MemoryPasses => 0;
        public long MemoryAllocatedBytes => 1L << 30;
        public void Start(bool cpu, bool ram, CpuMode mode = CpuMode.Normal) => Running = true;

        public void Stop()
        {
            if (Running)
                Gate.Wait(TimeSpan.FromSeconds(10));
            Running = false;
        }
    }

    [Fact]
    public async Task Fechamento_EstabilidadeQueDemoraParaParar_GravaOTempoAteAli_UmaVezSo()
    {
        var carga = new SlowStopCpuRam();
        var runner = new TestRunner(carga, new FakeGpuLoad(), new NoErrors(), time);
        var logs = new List<string>();
        var vm = Vm(stability: new StabilityRunner(runner), clock: time, log: (t, _) => { lock (logs) logs.Add(t); });
        var salvos = 0;
        vm.Finished += _ => salvos++;
        var linha = vm.StabilityRows[0];
        var run = vm.RunCommand.ExecuteAsync(linha);
        await Alimentar(runner, run, 12);
        await Esperar(() => linha.Minutes >= 12);

        // O processador não desliga em 200 ms: grava "fechado antes de terminar" com os 12 minutos, sem nota.
        vm.StopAndSave(TimeSpan.FromMilliseconds(200));
        var r = Assert.Single(store.LoadAll());
        Assert.Equal(("cpu-estabilidade-v1", "Interrompido", BenchmarksViewModel.ClosedEarlyReason), (r.TestId, r.Outcome, r.Reason));
        Assert.Null(r.Score);
        Assert.Equal(12, r.Details![StabilityRunner.MinutesKey]);
        Assert.Contains(logs, l => l.Contains("não parou") && l.Contains("12 min"));

        // A carga desliga depois: o fim atrasado não grava de novo.
        carga.Gate.Set();
        await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Single(store.LoadAll());
        Assert.Equal(1, salvos);
        Assert.Equal("Não terminou", linha.BadgeText);
        Assert.Equal("última vez: fechado antes de terminar, aos 12 min", linha.StabilitySub);
    }

    [Fact]
    public async Task Estabilidade_ErroQueNaoEDeOcupado_VaiParaOLogComOMotivo()
    {
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
        var logs = new List<(string Text, Exception? Ex)>();
        var vm = Vm(stability: new StabilityRunner(runner, time), clock: time, log: (t, e) => logs.Add((t, e)),
            memoryCheck: (_, _, _) => Task.FromException<MemoryCheckResult>(new InvalidOperationException("memória bloqueada pelo Windows")));

        await vm.RunCommand.ExecuteAsync(vm.StabilityRows[1]);

        Assert.Equal("A estabilidade parou com um erro: memória bloqueada pelo Windows", vm.Message);
        Assert.NotEqual(BenchmarksViewModel.BusyMessage, vm.Message);
        var (_, ex) = Assert.Single(logs);
        Assert.IsType<InvalidOperationException>(ex);
        Assert.False(vm.IsRunning);
    }

    [Fact]
    public void Apagar_MostraDesfazer_PoeDeVolta_ESomeDepoisDe6s()
    {
        BenchSamples.Seed(store);
        var vm = Vm(clock: time);
        vm.RefreshParts();
        var total = store.LoadAll().Count;
        string Melhor() => vm.Parts[0].Spec.Single(x => x.Key == "Melhor nota").Value;
        Assert.Equal("2.558 pontos", Melhor());

        // Apaga a melhor nota: a ficha acompanha e a faixa de cima mostra "Apagado." com o Desfazer.
        var maisNovo = vm.History[0];
        maisNovo.Note = "pasta térmica nova";
        vm.DeleteCommand.Execute(maisNovo);
        Assert.Equal(total - 1, store.LoadAll().Count);
        Assert.True(vm.CanUndo);
        Assert.Equal(BenchmarksViewModel.DeletedMessage, vm.Message);
        Assert.False(vm.ShowMessage);
        Assert.Equal("2.490 pontos", Melhor());

        vm.UndoDeleteCommand.Execute(null);
        Assert.Equal(total, store.LoadAll().Count);
        Assert.False(vm.CanUndo);
        Assert.Equal("2.558 pontos", Melhor());
        Assert.Equal("pasta térmica nova", vm.History[0].Note);

        // Sem clicar: o Desfazer some depois de 6 s e o apagado fica apagado.
        vm.DeleteCommand.Execute(vm.History[0]);
        time.Advance(TimeSpan.FromSeconds(5));
        Assert.True(vm.CanUndo);
        time.Advance(TimeSpan.FromSeconds(1.5));
        Assert.False(vm.CanUndo);
        Assert.Null(vm.Message);
        vm.UndoDeleteCommand.Execute(null);
        Assert.Equal(total - 1, store.LoadAll().Count);
    }

    [Fact]
    public void Anotacao_ContinuaAoTrocarDeTesteEVoltar()
    {
        BenchSamples.Seed(store);
        var vm = Vm();
        var teste = vm.Selected.Test;
        var parte = vm.Parts[0];
        vm.History[0].Note = "driver novo";
        vm.SelectPartCommand.Execute(vm.Parts[1]);
        vm.SelectCommand.Execute(vm.Rows.Single(r => r.Test == BenchmarkCatalog.RamLatency));
        vm.SelectPartCommand.Execute(parte);
        vm.SelectCommand.Execute(vm.Rows.Single(r => r.Test == teste));
        Assert.Equal("driver novo", vm.History[0].Note);
    }

    [Fact]
    public void Historico_GraficoDoTesteEscolhido_ComLatenciaInvertida()
    {
        BenchSamples.Seed(store);
        var vm = Vm();
        Assert.Equal([2410.0, 2490, 2470, 2558], vm.ChartValues);
        Assert.True(vm.HasChart);
        Assert.False(vm.ChartLowerIsBetter);
        vm.SelectPartCommand.Execute(vm.Parts[1]);
        vm.SelectCommand.Execute(vm.Rows.Single(r => r.Test == BenchmarkCatalog.RamLatency));
        Assert.Equal([91.0, 78.9], vm.ChartValues);
        Assert.True(vm.ChartLowerIsBetter);
        // As Estabilidades não têm histórico em linha (era a temperatura, que não é nota).
        Assert.All(vm.StabilityRows, r => Assert.Empty(r.HistoryPoints));
    }

    [Fact]
    public void HistoricoEmLinha_VariacaoPequenaNaoViraQueda_ELatenciaMelhorSobe()
    {
        var tam = new Size(300, 56);
        // 100 para 101 (1%): dentro da variação normal, a linha quase não sobe (antes ia de baixo até em cima).
        var pts = HistorySpark.Points([100, 101], tam);
        Assert.True(Math.Abs(pts[0].Y - pts[1].Y) < 0.25 * (tam.Height - 10), $"subiu {Math.Abs(pts[0].Y - pts[1].Y)}");
        Assert.True(pts[1].Y < pts[0].Y);
        // Diferença grande continua usando a altura toda.
        var grande = HistorySpark.Points([2410, 2558], tam);
        Assert.True(Math.Abs(grande[0].Y - grande[1].Y) > 0.6 * (tam.Height - 10));
        // Latência caindo de 91 para 78,9 ns é melhorar: a linha sobe.
        var lat = HistorySpark.Points([91, 78.9], tam, lowerIsBetter: true);
        Assert.True(lat[1].Y < lat[0].Y);
        Assert.True(HistorySpark.Points([91, 78.9], tam)[1].Y > HistorySpark.Points([91, 78.9], tam)[0].Y);
    }

    [Fact]
    public async Task TestesAoVivo_AvisoAcompanhaQuandoOMotivoMuda()
    {
        var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
        var ao = new TestsViewModel(runner, new SettingsStore(temp.Paths), () => null, a => a()) { BusyElsewhere = () => true };
        ao.RefreshBusy();
        Assert.Equal(TestsViewModel.BusyMessage, ao.LimitText);

        // Continua ocupado, mas agora é a Estabilidade (o motor dos testes rodando): a faixa troca o motivo.
        using var cts = new CancellationTokenSource();
        var estresse = runner.RunAsync(StabilityRunner.ProfileFor(BenchmarkCatalog.CpuStability), new RunOptions(), cts.Token);
        Assert.True(runner.IsRunning);
        ao.RefreshBusy();
        Assert.Equal(TestsViewModel.StabilityRunningText, ao.LimitText);
        cts.Cancel();
        await estresse.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public void VariacaoCurta()
    {
        var antes = BenchSamples.Result(BenchmarkCatalog.RamLatency, 0, 80);
        Assert.Equal("-13% desde a última", BenchmarksViewModel.ShortChange(new BenchmarkComparison(antes, 12.5, BenchmarkChange.Melhor), lowerIsBetter: true));
        Assert.Equal("+4% desde a última", BenchmarksViewModel.ShortChange(new BenchmarkComparison(antes, 4.1, BenchmarkChange.Melhor), lowerIsBetter: false));
        Assert.Equal("igual à última", BenchmarksViewModel.ShortChange(new BenchmarkComparison(antes, 1, BenchmarkChange.Igual), lowerIsBetter: false));
    }
}
