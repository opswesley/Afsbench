using System.Runtime.CompilerServices;
using AfsBench.App.Presentation;
using AfsBench.App.ViewModels;
using AfsBench.Core.Drivers;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

public sealed class ShellViewModelTests : IDisposable
{
    private readonly TempPaths temp = new();
    public void Dispose() => temp.Dispose();

    private HardwareViewModel Hw() =>
        new(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);

    private static SensorsViewModel Sens() => new(a => a());

    // Passos de 100 ms (como o App faz), devolvendo o maior pulo visto entre um passo e outro.
    private static double Ticks(ShellViewModel shell, ref double ms, double seconds)
    {
        var maxJump = 0.0;
        for (var end = ms + seconds * 1000; ms < end && shell.LoadingVisible; ms += 100)
        {
            var before = shell.LoadingPercent;
            shell.LoadingTick(TimeSpan.FromMilliseconds(ms));
            Assert.True(shell.LoadingPercent >= before, $"voltou em {ms} ms");
            maxJump = Math.Max(maxJump, shell.LoadingPercent - before);
        }
        return maxJump;
    }

    // Tela de carregamento: as etapas prontas não fazem a barra pular; ela sobe aos poucos, mostra a etapa que falta
    // e, com tudo pronto, completa e some.
    [Fact]
    public void Loading_RisesGradually_AndHidesWhenDone()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        Assert.False(shell.LoadingVisible);
        shell.BeginLoading([("sensores", "Abrindo os sensores", 60), ("pecas", "Lendo as peças", 40)], TimeSpan.FromSeconds(10));
        Assert.True(shell.LoadingVisible);
        Assert.Equal(0, shell.LoadingPercent);
        shell.LoadingStepDone("pecas");
        shell.LoadingStepDone("pecas"); // repetida não conta duas vezes
        shell.LoadingStepDone("outra"); // desconhecida é ignorada
        Assert.Equal(0, shell.LoadingPercent); // sem pulo: só sobe com o tempo
        Assert.Equal("Abrindo os sensores", shell.LoadingText);
        var ms = 0.0;
        var jump = Ticks(shell, ref ms, 2);
        Assert.True(jump <= ShellViewModel.LoadingStepMax + 1e-9, $"pulou {jump}");
        Assert.InRange(shell.LoadingPercent, 20, 40);
        shell.LoadingStepDone("sensores");
        Assert.True(shell.LoadingVisible); // ainda completa a barra antes de sair
        Ticks(shell, ref ms, 1);
        Assert.True(shell.LoadingVisible); // completa de forma suave, sem sumir de uma vez
        Ticks(shell, ref ms, 4);
        Assert.False(shell.LoadingVisible);
        Assert.Equal(100, shell.LoadingPercent);
    }

    // Esperando os sensores além do normal: a barra continua subindo devagar, nunca volta e não chega a 100 sozinha.
    [Fact]
    public void Loading_KeepsCreeping_WhileWaiting()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        shell.BeginLoading([("sensores", "Abrindo os sensores", 60), ("pecas", "Lendo as peças", 40)], TimeSpan.FromSeconds(10));
        shell.LoadingStepDone("pecas");
        var ms = 0.0;
        Ticks(shell, ref ms, 60);
        Assert.True(shell.LoadingVisible);
        Assert.True(shell.LoadingPercent is > 90 and < 100, $"{shell.LoadingPercent}");
        Assert.Equal(45, Math.Round(100 * ShellViewModel.TimeShare(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10))));
    }

    // Passou do tempo: a tela sai mesmo com etapa faltando (o resto termina por trás), mas a barra chega a 100% e fica um instante.
    [Fact]
    public void Loading_FinishHidesEvenIfStepsRemain_ButShows100First()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        shell.BeginLoading([("sensores", "Abrindo os sensores", 100)]);
        var ms = 0.0;
        Ticks(shell, ref ms, 8);
        shell.FinishLoading();
        var shown100 = false;
        for (var i = 0; i < 60 && shell.LoadingVisible; i++, ms += 100)
        {
            shell.LoadingTick(TimeSpan.FromMilliseconds(ms));
            shown100 |= shell.LoadingPercent >= 100 && shell.LoadingVisible;
        }
        Assert.True(shown100, "a barra tem que aparecer em 100% antes de sair");
        Assert.False(shell.LoadingVisible);
    }

    // No fim, a barra não pula: cada passo é no máximo um quinto do que falta (ou 3%).
    [Fact]
    public void Loading_FinishNeverJumpsAndNeverStartsHidden()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        shell.FinishLoading(); // sem tela de carregamento: não faz nada
        Assert.False(shell.LoadingVisible);
        shell.BeginLoading([("a", "A", 100)], TimeSpan.FromSeconds(10));
        var ms = 0.0;
        Ticks(shell, ref ms, 8);
        shell.LoadingStepDone("a");
        var jump = Ticks(shell, ref ms, 5);
        Assert.True(jump <= 100.0 / 5 + 1e-9, $"pulou {jump}");
    }

    [Fact] public void Shell_NotAdmin_ShowsWarning() => Assert.True(new ShellViewModel(() => false, Hw(), Sens()).ShowAdminWarning);
    [Fact]
    public async Task Shell_Report_SavesAndReveals_OrSaysItFailed()
    {
        string? shown = null;
        var ok = new ShellViewModel(() => true, Hw(), Sens()) { MakeReport = () => "r.html", RevealFile = f => shown = f };
        await ok.ReportCommand.ExecuteAsync(null);
        Assert.Equal("r.html", shown);
        Assert.StartsWith("Relatório salvo", ok.ReportText);

        var fail = new ShellViewModel(() => true, Hw(), Sens()) { MakeReport = () => throw new IOException("disco cheio") };
        await fail.ReportCommand.ExecuteAsync(null);
        Assert.StartsWith("Não foi possível", fail.ReportText);

        // Erro que não é de disco: aparece o motivo e vai para o log (antes o botão podia "não fazer nada").
        Exception? logged = null;
        var bug = new ShellViewModel(() => true, Hw(), Sens()) { MakeReport = () => throw new InvalidOperationException("WMI fora do ar"), LogReportError = e => logged = e };
        await bug.ReportCommand.ExecuteAsync(null);
        Assert.Equal("Não deu para gerar o relatório: WMI fora do ar", bug.ReportText);
        Assert.NotNull(logged);
    }

    [Fact] public void Shell_Admin_HidesWarning() => Assert.False(new ShellViewModel(() => true, Hw(), Sens()).ShowAdminWarning);

    // Os ViewModels das telas só servem de "página" aqui; sem rodar os construtores (alguns chamam o winget).
    private static T Page<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private ShellViewModel Full(bool battery = false, bool gpu = true) => new(() => true, Hw(), Sens(), null,
        Page<TestsViewModel>(), Page<MemoryViewModel>(), Page<GamesViewModel>(), Page<BenchmarksViewModel>(),
        Page<OptimizationViewModel>(), Page<OverviewViewModel>(), gpu ? Page<GpuViewModel>() : null, Page<NetworkViewModel>(),
        battery ? Page<BatteryViewModel>() : null, Page<AppsViewModel>(), Page<LibraryViewModel>(), Page<CompareViewModel>(),
        Page<EstimateViewModel>(), Page<DriversViewModel>(), Page<OcGuideViewModel>());

    private static string[] Tabs(ShellViewModel s, string area) => [.. s.Areas.First(a => a.Title == area).Tabs.Select(t => t.Title)];

    [Fact]
    public void Areas_OrdemEAbas()
    {
        var shell = Full();
        Assert.Equal(["Início", "Hardware", "Testes", "Benchmarks", "Jogos", "Ferramentas"], shell.Areas.Select(a => a.Title));
        Assert.Equal(["home", "cpu", "thermometer", "gauge", "gamepad", "wrench"], shell.Areas.Select(a => a.IconKey));
        Assert.Equal(["Peças", "Sensores", "Placa de vídeo"], Tabs(shell, "Hardware"));
        Assert.Equal(["Ao vivo", "Memória RAM"], Tabs(shell, "Testes"));
        Assert.Equal(["Benchmarks", "Resultados"], Tabs(shell, "Benchmarks"));
        Assert.Equal(["Agora", "Overlay", "Histórico", "Biblioteca", "FPS esperado"], Tabs(shell, "Jogos"));
        Assert.Equal(["Otimização", "Rede", "Programas", "Drivers", "Overclock na BIOS"], Tabs(shell, "Ferramentas"));
    }

    [Fact]
    public void Areas_Inicio_SemAbas()
    {
        var shell = Full();
        Assert.False(shell.Areas[0].HasTabs);
        Assert.IsType<OverviewViewModel>(shell.CurrentPage);
        // O Início tem o próprio topo: o título da área some só nele.
        Assert.False(shell.ShowAreaHeader);
        shell.SelectedArea = shell.Areas[1];
        Assert.True(shell.ShowAreaHeader);
        Assert.True(shell.Areas[1].HasTabs);
    }

    [Fact]
    public void Areas_BateriaSoComBateria()
    {
        Assert.DoesNotContain("Bateria", Tabs(Full(), "Hardware"));
        Assert.Equal(["Peças", "Sensores", "Placa de vídeo", "Bateria"], Tabs(Full(battery: true), "Hardware"));
    }

    [Fact]
    public void Areas_SemGpu_SemAbaPlacaDeVideo() =>
        Assert.Equal(["Peças", "Sensores"], Tabs(Full(gpu: false), "Hardware"));

    [Fact]
    public void DockFontSize_1366_NomesSempreVisiveisEMenores()
    {
        Assert.True(ShellViewModel.DockFontSize(1366) < ShellViewModel.DockFontSize(1500));
        Assert.True(ShellViewModel.DockFontSize(1366) >= 10);
    }

    // Só com os obrigatórios: Início aponta para Hardware e as áreas vazias não aparecem.
    [Fact]
    public void Areas_SoHardware_InicioEHardware()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        Assert.Equal(["Início", "Hardware"], shell.Areas.Select(a => a.Title));
        Assert.IsType<HardwareViewModel>(shell.CurrentPage);
    }

    [Fact]
    public void TrocarArea_AbreAPrimeiraAba_ETrocarAbaMudaAPagina()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        shell.SelectedArea = shell.Areas[1];
        Assert.Equal("Peças", shell.SelectedTab?.Title);
        Assert.IsType<HardwareViewModel>(shell.CurrentPage);
        shell.SelectedTab = shell.Areas[1].Tabs[1];
        Assert.IsType<SensorsViewModel>(shell.CurrentPage);
        // Volta para a área: abre na aba em que estava.
        shell.SelectedArea = shell.Areas[0];
        shell.SelectedArea = shell.Areas[1];
        Assert.Equal("Sensores", shell.SelectedTab?.Title);
    }

    [Fact]
    public void Jogos_AbaDoShell_TrocaASecaoDoGames_ENoSentidoContrario()
    {
        var games = Page<GamesViewModel>();
        var shell = new ShellViewModel(() => true, Hw(), Sens(), games: games);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Jogos");
        Assert.Equal("agora", games.Tab);
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Histórico");
        Assert.Equal("historico", games.Tab);
        Assert.Same(games, shell.CurrentPage);
        // Botão dentro da tela de jogos ("Trocar modelo") pede o overlay: a pílula acompanha.
        games.ShowTabCommand.Execute("overlay");
        Assert.Equal("Overlay", shell.SelectedTab?.Title);
    }

    [Fact]
    public void ShowPage_VaiParaAAreaEAbaDaPagina()
    {
        var shell = Full();
        var library = (LibraryViewModel)shell.Areas.First(a => a.Title == "Jogos").Tabs.First(t => t.Title == "Biblioteca").Page;
        shell.ShowPage(library);
        Assert.Equal("Jogos", shell.SelectedArea.Title);
        Assert.Same(library, shell.CurrentPage);
    }

    [Fact]
    public void Pincel_AbreEFechaAsConfiguracoes()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        shell.OpenSettingsCommand.Execute(null);
        Assert.True(shell.IsSettingsOpen);
        shell.OpenSettingsCommand.Execute(null);
        Assert.False(shell.IsSettingsOpen);
    }

    [Fact]
    public async Task Relatorio_FechaOMenu()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens(), games: Page<GamesViewModel>()) { MakeReport = () => "r.html" };
        shell.ReportMenuOpen = true;
        await shell.ReportCommand.ExecuteAsync(null);
        Assert.False(shell.ReportMenuOpen);
        Assert.StartsWith("Relatório salvo", shell.ReportText);
        // Sem o gerador de relatório de jogos montado, o item fica desligado.
        Assert.False(shell.GamesReportCommand.CanExecute(null));
    }

    [Fact]
    public void Shell_AdminWithoutPawnIo_ShowsDriverWarning()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens(), new FakeDriverInstaller { Installed = false });
        Assert.True(shell.ShowPawnIoWarning);
        Assert.Equal("Driver PawnIO não instalado: sem temperatura do processador e sem sensores da placa-mãe.", shell.PawnIoText);
    }

    [Fact]
    public void Shell_PawnIoInstalled_HidesDriverWarning() =>
        Assert.False(new ShellViewModel(() => true, Hw(), Sens(), new FakeDriverInstaller { Installed = true }).ShowPawnIoWarning);

    // Sem admin já existe o aviso de administrador; não empilha dois avisos.
    [Fact]
    public void Shell_NotAdmin_NoDriverWarning() =>
        Assert.False(new ShellViewModel(() => false, Hw(), Sens(), new FakeDriverInstaller { Installed = false }).ShowPawnIoWarning);

    [Theory]
    [InlineData(DriverInstallResult.Installed, "PawnIO instalado! Falta só reiniciar o AfsBench para ele ler a temperatura do processador e os sensores da placa-mãe.")]
    [InlineData(DriverInstallResult.NotInstalled, "A instalação do PawnIO não foi concluída.")]
    [InlineData(DriverInstallResult.InstallerRejected, "O instalador do PawnIO na pasta do programa não tem a assinatura oficial e não foi executado.")]
    [InlineData(DriverInstallResult.OpenedWebsite, "Abri o site oficial do PawnIO para você baixar e instalar.")]
    public async Task Shell_InstallPawnIo_ShowsResult(DriverInstallResult result, string expected)
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens(), new FakeDriverInstaller { Installed = false, Result = result });
        await shell.InstallPawnIoCommand.ExecuteAsync(null);
        Assert.Equal(expected, shell.PawnIoText);
        Assert.False(shell.IsInstallingPawnIo);
        Assert.Equal(result == DriverInstallResult.Installed, shell.PawnIoJustInstalled);
        Assert.Equal(result != DriverInstallResult.Installed, shell.CanInstallPawnIo);
    }

    [Fact]
    public async Task Shell_AfterInstallingPawnIo_TheRestartButtonRestartsTheApp()
    {
        var restarts = 0;
        var shell = new ShellViewModel(() => true, Hw(), Sens(), new FakeDriverInstaller { Installed = false, Result = DriverInstallResult.Installed }) { RestartApp = () => restarts++ };
        shell.RestartNowCommand.Execute(null);
        Assert.Equal(1, restarts); // o botão só aparece depois de instalar, mas o comando funciona sempre
        await shell.InstallPawnIoCommand.ExecuteAsync(null);
        Assert.True(shell.PawnIoJustInstalled);
        shell.RestartNowCommand.Execute(null);
        Assert.Equal(2, restarts);
    }
}

public sealed class HardwareViewModelTests : IDisposable
{
    private readonly TempPaths temp = new();
    private readonly FakeCollector collector = new();
    private readonly InventoryStore store;
    private readonly HardwareViewModel vm;

    public HardwareViewModelTests()
    {
        store = new InventoryStore(temp.Paths);
        vm = new HardwareViewModel(collector, store, NullLogger<HardwareViewModel>.Instance);
    }

    public void Dispose() => temp.Dispose();

    [Fact]
    public async Task Init_ShowsSavedImmediately_ThenUpdatesAloneWhenHardwareChanged()
    {
        store.Save(Samples.Inventory());
        collector.Next = Samples.Inventory() with { Gpus = [Samples.Gt710()] };
        await vm.InitializeAsync();
        Assert.NotNull(vm.Inventory);
        // Peça trocada: o programa já relê e salva sozinho (sem pedir "Ler de novo").
        Assert.Equal(Samples.Gt710().Name, vm.Inventory.Gpus[0].Name);
        Assert.False(vm.HardwareChanged);
        Assert.Equal("Detectei hardware diferente do salvo e atualizei a leitura sozinho.", vm.StatusText);
        Assert.Equal(Samples.Gt710().Name, store.Load()!.Gpus[0].Name);
    }

    [Fact]
    public async Task Init_SameHardware_NoFlag()
    {
        store.Save(Samples.Inventory());
        collector.Next = Samples.Inventory();
        await vm.InitializeAsync();
        Assert.False(vm.HardwareChanged);
    }

    [Fact]
    public async Task Init_NothingSaved_AnalyzesAutomatically()
    {
        collector.Next = Samples.Inventory();
        await vm.InitializeAsync();
        Assert.NotNull(vm.Inventory);
        Assert.StartsWith("Análise concluída", vm.StatusText);
    }

    [Fact]
    public async Task Init_CurrentHasFailedSection_NoFlag()
    {
        store.Save(Samples.Inventory());
        collector.Next = Samples.Inventory() with { Gpus = [], FailedSections = [AfsBench.Core.Hardware.InventorySections.Gpus] };
        await vm.InitializeAsync();
        Assert.False(vm.HardwareChanged);
    }

    [Fact]
    public async Task Analyze_SavesAndClearsFlag()
    {
        collector.Next = Samples.Inventory();
        await vm.AnalyzeCommand.ExecuteAsync(null);
        Assert.NotNull(store.Load());
        Assert.NotNull(vm.Inventory);
        Assert.False(vm.HardwareChanged);
        Assert.False(vm.IsBusy);
        Assert.NotEmpty(vm.Sections);
    }

    [Fact]
    public async Task RefreshDrives_PedidoDuranteALeitura_RodaDeNovoDepois()
    {
        var calls = 0;
        using var gate = new ManualResetEventSlim(false);
        var hw = new HardwareViewModel(collector, store, NullLogger<HardwareViewModel>.Instance)
        {
            ReadDrives = () =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                    gate.Wait();
                return [];
            },
        };
        var first = hw.RefreshDrivesAsync();
        await hw.RefreshDrivesAsync(); // chega com a primeira ainda lendo: fica pendente
        gate.Set();
        await first;
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Analyze_DuasVezesJuntas_RodaUmaSo_EAVerificacaoRapidaVelhaEDescartada()
    {
        collector.Next = Samples.Inventory();
        collector.Gate = new TaskCompletionSource();
        var a = vm.AnalyzeCommand.ExecuteAsync(null);
        await vm.AnalyzeCommand.ExecuteAsync(null); // o segundo é ignorado enquanto o primeiro roda
        Assert.Equal(1, collector.Calls);
        collector.Gate.SetResult();
        await a;
        Assert.Equal(1, collector.Calls);
    }

    [Fact]
    public async Task Analyze_UsesLatestDiskSensors()
    {
        var model = Samples.Inventory().Disks[0].Model;
        var enriched = new HardwareViewModel(collector, store, NullLogger<HardwareViewModel>.Instance,
            () => new SensorSnapshot(DateTimeOffset.Now,
                [new SensorReading("/ssd/0/life", "/ssd/0", model, "Disco", SensorKind.Other, "Life", 88, "%")]));
        collector.Next = Samples.Inventory();
        await enriched.AnalyzeCommand.ExecuteAsync(null);
        Assert.Equal(88, enriched.Inventory!.Disks[0].LifePercent);
        Assert.Equal(88, store.Load()!.Disks[0].LifePercent);
    }

    [Fact]
    public async Task Analyze_CollectorThrows_ShowsMessage()
    {
        collector.Throw = true;
        await vm.AnalyzeCommand.ExecuteAsync(null);
        Assert.Equal("Não foi possível concluir a análise. Detalhes no log.", vm.StatusText);
        Assert.False(vm.IsBusy);
    }
}

public class InventoryPresenterTests
{
    private static IEnumerable<InfoRow> Rows(string section) =>
        InventoryPresenter.Build(Samples.Inventory()).Single(s => s.Title == section).Cards.SelectMany(c => c.Rows);

    [Fact]
    public void Sections_InOrder() =>
        Assert.Equal(["Sistema", "Placa-mãe", "Processador", "Memória", "Armazenamento", "Placa de vídeo", "Monitores"],
            InventoryPresenter.Build(Samples.Inventory()).Select(s => s.Title));

    [Fact] public void Memory_ShowsCapacity() => Assert.Contains(Rows("Memória"), r => r.Label == "Capacidade" && r.Value == "8 GB");
    [Fact]
    public void Memory_UnknownManufacturerAndModel_ShowsSemLeitura()
    {
        var inv = Samples.Inventory() with { Memory = [new("DIMM_A1", 8L << 30, "DDR4", 2400, 2400, null, "XYZ-0001", "1")] };
        var rows = InventoryPresenter.Build(inv).Single(s => s.Title == "Memória").Cards[0].Rows;
        Assert.Contains(rows, r => r.Label == "Fabricante" && r.Value == "sem leitura");
    }
    [Fact] public void Disk_MissingTemperature_ShowsSemLeitura() => Assert.Contains(Rows("Armazenamento"), r => r.Label == "Temperatura" && r.Value == "sem leitura");
    [Fact] public void Monitor_ShowsCurrentAndMaxRefresh() => Assert.Contains(Rows("Monitores"), r => r.Label == "Taxa de atualização" && r.Value == "60 Hz (aceita até 75 Hz)");
    [Fact] public void Bios_DateInBrazilianFormat() => Assert.Contains(Rows("Placa-mãe"), r => r.Label == "Data da BIOS" && r.Value == "26/11/2024");
    [Fact] public void Gpu_Vram() => Assert.Contains(Rows("Placa de vídeo"), r => r.Label == "VRAM" && r.Value == "8 GB");

    private static IEnumerable<InfoRow> DiskRows(AfsBench.Core.Hardware.DiskInfo disk) =>
        InventoryPresenter.Build(Samples.Inventory() with { Disks = [disk] }).Single(s => s.Title == "Armazenamento").Cards[0].Rows;

    private static AfsBench.Core.Hardware.DiskInfo Ssd() => Samples.Inventory().Disks[0];

    [Fact] public void Disk_ShowsLifePercent() => Assert.Contains(DiskRows(Ssd() with { LifePercent = 88 }), r => r.Label == "Vida" && r.Value == "88%");
    [Fact] public void Disk_ShowsSituation() => Assert.Contains(DiskRows(Ssd() with { LifePercent = 88 }), r => r.Label == "Situação" && r.Value == "Saudável");
    [Fact] public void Disk_LowLife_ShowsReason() => Assert.Contains(DiskRows(Ssd() with { LifePercent = 15 }), r => r.Label == "Situação" && r.Value == "Atenção: vida restante baixa (15%)");
    [Fact] public void Disk_DataWritten() => Assert.Contains(DiskRows(Ssd() with { DataWrittenGb = 48687 }), r => r.Label == "Total gravado" && r.Value == "48.687 GB");
    [Fact] public void Disk_HoursWithThousandsSeparator() => Assert.Contains(DiskRows(Ssd() with { PowerOnHours = 11893 }), r => r.Label == "Horas ligado" && r.Value == "11.893");

    [Fact]
    public void Disk_Usb_TypeIsExternal() =>
        Assert.Contains(DiskRows(new("Mass Storage Device", null, 32L << 30, null, "USB", null, null, null, null)), r => r.Label == "Tipo" && r.Value == "Externo (USB)");

    [Fact]
    public void Memory_UnknownManufacturer_InferredFromPartNumber()
    {
        var inv = Samples.Inventory() with { Memory = [new("DIMM_C1", 8L << 30, "DDR4", 2667, 2400, null, "RM-D4-8G-3200Z", "1")] };
        var rows = InventoryPresenter.Build(inv).Single(s => s.Title == "Memória").Cards[0].Rows;
        Assert.Contains(rows, r => r.Label == "Fabricante" && r.Value == "Rise Mode (pelo modelo)");
    }
}

public class SensorsViewModelTests
{
    private readonly SensorsViewModel vm = new(a => a());

    [Fact]
    public void Sensors_UpdatesRowsInPlace()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 50)));
        var row = vm.Groups[0].Rows[0];
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 63.5)));
        Assert.Same(row, vm.Groups[0].Rows[0]);
        Assert.Equal("63,5 °C", row.ValueText);
    }

    [Fact]
    public void SensorRow_NullValue_ShowsSemLeitura()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/hotspot", null)));
        Assert.Equal("sem leitura", vm.Groups[0].Rows[0].ValueText);
    }

    [Fact]
    public void Sensors_RemovesVanishedSensor()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("a", 1), Samples.Reading("b", 2)));
        vm.Apply(Samples.Snapshot(Samples.Reading("a", 1)));
        Assert.Single(vm.Groups[0].Rows);
    }

    [Fact]
    public void Sensors_RemovesVanishedComponent()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("a", 1), Samples.Reading("x", 1, component: "NVIDIA GeForce GT 710")));
        vm.Apply(Samples.Snapshot(Samples.Reading("a", 1)));
        Assert.Single(vm.Groups);
    }

    [Fact]
    public void Sensors_GroupsByComponent()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("a", 1), Samples.Reading("x", 1, component: "Ryzen 7 5700X")));
        Assert.Equal(2, vm.Groups.Count);
    }

    [Fact]
    public void Sensors_SameNameDifferentDevices_TwoGroups()
    {
        vm.Apply(Samples.Snapshot(
            Samples.Reading("/hdd/0/temp", 35, component: "ST2000DM008", componentId: "/hdd/0"),
            Samples.Reading("/hdd/1/temp", 41, component: "ST2000DM008", componentId: "/hdd/1")));
        Assert.Equal(2, vm.Groups.Count);
    }

    [Fact]
    public void Sensors_PollFailed_ShowsSemLeitura()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 50)));
        vm.MarkNoReading();
        Assert.Equal("sem leitura", vm.Groups[0].Rows[0].ValueText);
    }

    [Fact]
    public void Sensors_LoadHasNoDecimals()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("load", 97.6, kind: SensorKind.Load, unit: "%")));
        Assert.Equal("98%", vm.Groups[0].Rows[0].ValueText);
    }

    [Fact]
    public void MinMax_AtualizaEZera()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 40)));
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 50)));
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", null)));
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 45)));
        var row = vm.Groups[0].Rows[0];
        Assert.Equal(40, row.Min);
        Assert.Equal(50, row.Max);
        Assert.Equal(SensorDisplayKind.Temperatura, row.Kind);
        Assert.Equal("40", row.MinText);
        Assert.Equal("50", row.MaxText);

        vm.ResetMinMaxCommand.Execute(null);
        Assert.Equal(45, row.Min);
        Assert.Equal(45, row.Max);

        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 47)));
        Assert.Equal(45, row.Min);
        Assert.Equal(47, row.Max);
    }

    [Fact]
    public void MinMax_SemLeituraAinda_Traco()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/hotspot", null)));
        var row = vm.Groups[0].Rows[0];
        Assert.Null(row.Min);
        Assert.Equal("-", row.MinText);
        Assert.Equal("-", row.MaxText);
        Assert.False(row.HasReading);
    }

    [Fact]
    public void Pecas_CadaTipoNoSeuCartaoEAsLeiturasPorTipo()
    {
        vm.Apply(Samples.Snapshot(
            new SensorReading("c/t", "/cpu", "Ryzen 7 5700X", "CPU", SensorKind.Temperature, "CPU Package", 46, "°C"),
            new SensorReading("c/c", "/cpu", "Ryzen 7 5700X", "CPU", SensorKind.Clock, "CPU Core #1", 3400, "MHz"),
            new SensorReading("c/l", "/cpu", "Ryzen 7 5700X", "CPU", SensorKind.Load, "CPU Total", 7, "%"),
            new SensorReading("d0/t", "/hdd/0", "SSD Gigabyte", "Disco", SensorKind.Temperature, "Temperature", 38, "°C"),
            new SensorReading("d1/t", "/hdd/1", "ST2000DM008", "Disco", SensorKind.Temperature, "Temperature", 34, "°C"),
            new SensorReading("n/d", "/nic", "Ethernet", "Rede", SensorKind.Throughput, "Download Speed", 150_000, "B/s"),
            new SensorReading("m/f", "/mb", "X99-H9S", "Placa-mãe", SensorKind.Fan, "Fan #1", 1120, "RPM")));

        Assert.Equal(["Temperaturas", "Clocks", "Uso"], vm.Cpu.Sections.Select(s => s.Title));
        Assert.Equal("Ryzen 7 5700X", vm.Cpu.Model);
        Assert.Equal("Pacote", vm.Cpu.Sections[0].Rows[0].DisplayName); // o nome do LHM em português
        Assert.Equal("CPU Package", vm.Cpu.Sections[0].Rows[0].Name);
        Assert.Equal("46", vm.Cpu.Sections[0].Rows[0].ValueNumber);
        Assert.Equal("°C", vm.Cpu.Sections[0].Rows[0].UnitText);
        Assert.Equal("3.400", vm.Cpu.Sections[1].Rows[0].ValueNumber);

        // Dois discos no mesmo cartão: o nome do disco vai na frente da leitura.
        Assert.Equal("SSD Gigabyte e ST2000DM008", vm.Disks.Model); // nomes curtos vão juntos
        Assert.Equal(["SSD Gigabyte: Temperatura", "ST2000DM008: Temperatura"], vm.Disks.Sections[0].Rows.Select(r => r.DisplayName));
        Assert.Equal("ST2000DM008", vm.Disks.Sections[0].Rows[1].DeviceName);
        Assert.Null(vm.Cpu.Sections[0].Rows[0].DeviceName);
        Assert.Equal(SensorDisplayKind.Ventoinha, vm.Board.Sections.Single().Kind);
        Assert.Equal(SensorDisplayKind.Uso, vm.Net.Sections.Single().Kind);
        Assert.False(vm.Gpu.HasRows);
        Assert.Equal("sem leitura", vm.Gpu.Model);
    }

    [Fact]
    public void Procurar_DeixaSoAsLeiturasComOTexto()
    {
        vm.Apply(Samples.Snapshot(
            new SensorReading("c/t", "/cpu", "Xeon", "CPU", SensorKind.Temperature, "CPU Package", 46, "°C"),
            new SensorReading("c/c", "/cpu", "Xeon", "CPU", SensorKind.Clock, "CPU Core #1", 3400, "MHz"),
            new SensorReading("g/t", "/gpu", "RTX 5060", "GPU", SensorKind.Temperature, "GPU Core", 44, "°C")));

        vm.Search = "package";
        Assert.True(vm.Cpu.Sections[0].IsVisible);
        Assert.False(vm.Cpu.Sections[1].IsVisible);
        Assert.False(vm.Gpu.HasVisibleRows);
        Assert.True(vm.Gpu.HasRows);

        // O nome da peça também vale: "vídeo" mostra tudo da placa de vídeo, com ou sem acento.
        vm.Search = "video";
        Assert.True(vm.Gpu.HasVisibleRows);
        Assert.False(vm.Cpu.HasVisibleRows);

        // O título do grupo também vale: "temperatura" mostra as temperaturas de todas as peças.
        vm.Search = "temperatura";
        Assert.True(vm.Cpu.Sections[0].IsVisible);
        Assert.False(vm.Cpu.Sections[1].IsVisible);
        Assert.True(vm.Gpu.HasVisibleRows);

        vm.Search = "";
        Assert.True(vm.Cpu.Sections.All(s => s.IsVisible));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NaNOuInfinito_ViraSemLeitura(double valor)
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 50)));
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", valor)));
        var row = vm.Groups[0].Rows[0];
        Assert.Equal("sem leitura", row.ValueText);
        Assert.Equal("sem leitura", row.ValueNumber);
        Assert.False(row.HasReading);
        Assert.Equal(50, row.Max);

        vm.Apply(Samples.Snapshot(Samples.Reading("net/down", valor, kind: SensorKind.Throughput, unit: "B/s")));
        Assert.Equal("sem leitura", vm.Groups[0].Rows[0].ValueText);
        Assert.Equal("-", vm.Groups[0].Rows[0].MaxText);
    }

    [Fact]
    public void Zerar_SemValorAgora_VoltaParaTraco()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 40)));
        vm.Apply(Samples.Snapshot(Samples.Reading("gpu/temp", 50)));
        vm.MarkNoReading();
        vm.ResetMinMaxCommand.Execute(null);
        var row = vm.Groups[0].Rows[0];
        Assert.Null(row.Min);
        Assert.Null(row.Max);
        Assert.Equal("-", row.MinText);
        Assert.Equal("-", row.MaxText);
    }

    [Fact]
    public void Velocidade_MinMaxSempreEmMBs()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("down", 1_048_000, kind: SensorKind.Throughput, unit: "B/s")));
        vm.Apply(Samples.Snapshot(Samples.Reading("down", 51_500_000, kind: SensorKind.Throughput, unit: "B/s")));
        vm.Apply(Samples.Snapshot(Samples.Reading("down", 150_000, kind: SensorKind.Throughput, unit: "B/s")));
        var row = vm.Groups[0].Rows[0];
        Assert.Equal(("146,5", "KB/s"), (row.ValueNumber, row.UnitText));
        Assert.Equal("0,1 MB/s", row.MinText);
        Assert.Equal("49,1 MB/s", row.MaxText);
    }

    [Fact]
    public void TotalAcumulado_SemMinMax()
    {
        vm.Apply(Samples.Snapshot(Samples.Reading("Data Downloaded", 3.1, kind: SensorKind.Data, unit: "GB")));
        vm.Apply(Samples.Snapshot(Samples.Reading("Data Downloaded", 3.4, kind: SensorKind.Data, unit: "GB")));
        var row = vm.Groups[0].Rows[0];
        Assert.Equal("Recebido desde que ligou", row.Label);
        Assert.Equal("3,4", row.ValueNumber);
        Assert.Equal("-", row.MinText);
        Assert.Equal("-", row.MaxText);
    }
}

public sealed class PurgeSummaryTests
{
    [Fact]
    public void LittleStandby_ExplainsThereWasNothingToFree()
    {
        Assert.StartsWith("Quase não havia memória em espera", OptimizationViewModel.PurgeSummary(0, null, 169L << 20, 160L << 20));
        Assert.StartsWith("Em espera: 6", OptimizationViewModel.PurgeSummary(5L << 30, null, 6L << 30, 1L << 30));
        Assert.StartsWith("Não deu", OptimizationViewModel.PurgeSummary(0, "é preciso administrador", null, null));
    }
}
