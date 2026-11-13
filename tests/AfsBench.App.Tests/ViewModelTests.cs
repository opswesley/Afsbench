using AfsBench.App.Presentation;
using AfsBench.App.ViewModels;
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

    [Fact] public void Shell_NotAdmin_ShowsWarning() => Assert.True(new ShellViewModel(() => false, Hw(), Sens()).ShowAdminWarning);
    [Fact] public void Shell_Admin_HidesWarning() => Assert.False(new ShellViewModel(() => true, Hw(), Sens()).ShowAdminWarning);

    [Fact]
    public void Shell_NavItems_InPortuguese() =>
        Assert.Equal(["Visão geral", "Hardware", "Sensores"], new ShellViewModel(() => true, Hw(), Sens()).NavItems.Select(n => n.Title));

    [Fact]
    public void Shell_SelectingNav_ChangesPage()
    {
        var shell = new ShellViewModel(() => true, Hw(), Sens());
        shell.SelectedNav = shell.NavItems[2];
        Assert.IsType<SensorsViewModel>(shell.CurrentPage);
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
    public async Task Init_ShowsSavedImmediately_ThenFlagsChange()
    {
        store.Save(Samples.Inventory());
        collector.Next = Samples.Inventory() with { Gpus = [Samples.Gt710()] };
        await vm.InitializeAsync();
        Assert.NotNull(vm.Inventory);
        Assert.Equal("NVIDIA GeForce RTX 5060", vm.Inventory.Gpus[0].Name); // não troca o salvo sozinho
        Assert.True(vm.HardwareChanged);
        Assert.Equal("Detectei hardware diferente do salvo. Quer analisar de novo?", vm.StatusText);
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
    public async Task Init_NothingSaved_AsksToAnalyze()
    {
        collector.Next = Samples.Inventory();
        await vm.InitializeAsync();
        Assert.Null(vm.Inventory);
        Assert.Equal("Nenhuma análise ainda. Clique em Analisar.", vm.StatusText);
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
    [Fact] public void Memory_MissingManufacturer_ShowsSemLeitura() => Assert.Contains(Rows("Memória"), r => r.Label == "Fabricante" && r.Value == "sem leitura");
    [Fact] public void Disk_MissingTemperature_ShowsSemLeitura() => Assert.Contains(Rows("Armazenamento"), r => r.Label == "Temperatura" && r.Value == "sem leitura");
    [Fact] public void Monitor_ShowsCurrentAndMaxRefresh() => Assert.Contains(Rows("Monitores"), r => r.Label == "Taxa de atualização" && r.Value == "60 Hz (aceita até 75 Hz)");
    [Fact] public void Bios_DateInBrazilianFormat() => Assert.Contains(Rows("Placa-mãe"), r => r.Label == "Data da BIOS" && r.Value == "26/11/2024");
    [Fact] public void Gpu_Vram() => Assert.Contains(Rows("Placa de vídeo"), r => r.Label == "VRAM" && r.Value == "8 GB");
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
        vm.Apply(Samples.Snapshot(Samples.Reading("a", 1), Samples.Reading("x", 1, component: "Intel Xeon E5-2667 v4")));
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
}
