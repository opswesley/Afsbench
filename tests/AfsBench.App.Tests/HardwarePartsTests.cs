using AfsBench.App.Presentation;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Hardware;
using AfsBench.Core.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

/// <summary>Hardware > Peças: as fichas do PC do Lucas, os valores em laranja, a cópia em texto e a tela inteira.</summary>
[Collection("Headless")]
public sealed class HardwarePartsTests : IDisposable
{
    private readonly TempPaths temp = new();

    public void Dispose() => temp.Dispose();

    // O PC do Lucas, com o HD externo quase cheio (31 GB livres de 465 GB).
    internal static HardwareInventory Inventory() => HomeSamples.Desktop() with
    {
        Disks =
        [
            new DiskInfo("GIGABYTE GP-GSTFS31480GNTD", null, 480_103_981_056, "SSD", "SATA", "Saudável", 34, 9120, null) { LifePercent = 92 },
            new DiskInfo("ST2000DM008-2UB102", null, 2_000_398_934_016, "HDD", "SATA", "Saudável", 38, 21400, null),
            new DiskInfo("WDC WD5000LPVX USB Device", null, 500_107_862_016, null, "USB", null, null, null, null),
        ],
    };

    internal static IReadOnlyList<DriveCard> Drives() =>
    [
        new("C:", "Sistema", "SSD", "NTFS", "SSD Gigabyte", 447L << 30, 197L << 30, false),
        new("D:", "Externo", "HD", "NTFS", "HD externo", 465L << 30, 31L << 30, true),
        new("Z:", "Jogos", "HD", "NTFS", "HD Seagate", 1863L << 30, 612L << 30, false),
    ];

    private HardwareViewModel Vm(MachineLayout? layout)
    {
        var store = new InventoryStore(temp.Paths);
        store.Save(Inventory());
        var time = new FakeTimeProvider(HomeSamples.Now);
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var vm = new HardwareViewModel(new FakeCollector { Next = Inventory() }, store, NullLogger<HardwareViewModel>.Instance)
        {
            ReadDrives = Drives,
            Time = time,
        };
        vm.Layout = () => layout;
        vm.Chipset = () => "X99";
        return vm;
    }

    private static async Task Ready(HardwareViewModel vm)
    {
        await vm.InitializeAsync();
        await vm.RefreshDrivesAsync();
    }

    [Fact]
    public async Task Fichas_PcDoLucas_AvisosEmLaranja()
    {
        var vm = Vm(HomeSamples.Layout());
        await Ready(vm);

        Assert.Equal(["ram.speed", "gpu.pcie", "monitor.hz:AOC 24G2", "disk.free:D"], vm.HotKeys);
        Assert.Equal("Intel Xeon E5-2667 v4", vm.CpuCard.Model);
        Assert.Equal(["Básico", "Velocidade", "Recursos"], vm.CpuCard.Sections.Select(s => s.Title));

        // Memória: B1 sozinho e C1 com D1 juntos, as velocidades em laranja.
        Assert.Equal(["Resumo", "B1", "C1 e D1"], vm.RamCard.Sections.Select(s => s.Title));
        var cd = vm.RamCard.Sections[2].Rows;
        Assert.Contains(new PartRow("Aceitam", "2667 MT/s", true), cd);
        Assert.Contains(new PartRow("Rodando a", "2400 MT/s", true), cd);
        Assert.Contains(new PartRow("Slot vazio", "A1"), vm.RamCard.Sections[0].Rows);

        Assert.Contains(new PartRow("Funcionando em", "PCIe x8", true), vm.GpuCard.Sections.Single(s => s.Title == "Ligação").Rows);
        Assert.Contains(new PartRow("Atualização agora", "60 Hz", true), vm.MonitorCard.Sections[0].Rows);
        Assert.Contains(new PartRow("Atualização agora", "60 Hz", false), vm.MonitorCard.Sections[1].Rows);
        var d = vm.DiskCard.Sections.Single(s => s.Title == "D: Externo");
        Assert.Contains(new PartRow("Livre", "31 GB de 465 GB", true), d.Rows);
        Assert.True(d.HasBar && d.Full);
        Assert.Equal(1 - 31.0 / 465, d.Used!.Value, 3);
        Assert.Equal("Quase cheia: o Windows e os jogos ficam lentos com menos de 10% livre.", d.Warning);
        var c = vm.DiskCard.Sections.Single(s => s.Title == "C: sistema");
        Assert.True(c.HasBar);
        Assert.False(c.Full);
        Assert.Contains(new PartRow("Ligação", "cabo, 1 Gbps"), vm.NetCard.Sections[0].Rows);
        Assert.Contains(new PartRow("Chipset", "Intel X99"), vm.BoardCard.Sections[0].Rows);
    }

    [Fact]
    public async Task Fichas_SemLayout_SoOInventario()
    {
        var vm = Vm(null);
        await Ready(vm);
        Assert.Equal(["ram.speed", "monitor.hz:AOC 24G2", "disk.free:D"], vm.HotKeys);
        Assert.Contains(new PartRow("Funcionando em", "sem leitura"), vm.GpuCard.Sections.Single(s => s.Title == "Ligação").Rows);
        Assert.Equal("sem leitura", vm.NetCard.Model);
    }

    [Fact]
    public async Task CopiarFicha_TextoComTodasAsPecas()
    {
        var vm = Vm(HomeSamples.Layout());
        await Ready(vm);
        string? copied = null;
        vm.CopyText = t => { copied = t; return Task.FromResult(true); };
        await vm.CopyFichaCommand.ExecuteAsync(null);

        Assert.NotNull(copied);
        Assert.StartsWith("Ficha do PC (AfsBench, 22/11/2026 15:23)", copied);
        foreach (var name in new[] { "Processador:", "Rede:", "Placa de vídeo:", "Sistema:", "Memória RAM:", "Monitores:", "Discos:", "Placa-mãe:" })
            Assert.Contains(name, copied);
        Assert.Contains("    Rodando a: 2400 MT/s (vale olhar)", copied);
        Assert.DoesNotContain("—", copied);
        Assert.Equal("Ficha copiada. É só colar onde quiser.", vm.CopyMessage);
        Assert.Null(vm.StatusText); // a situação da leitura (e o aviso de hardware diferente) fica como estava
    }

    [Fact]
    public async Task CopiarFicha_SemAreaDeTransferencia_AvisaQueNaoDeu()
    {
        var vm = Vm(HomeSamples.Layout());
        await Ready(vm);
        vm.CopyText = _ => Task.FromResult(false);
        await vm.CopyFichaCommand.ExecuteAsync(null);
        Assert.Equal("Não deu para copiar agora. Tente de novo.", vm.CopyMessage);
        vm.CopyText = _ => throw new InvalidOperationException("sem janela");
        await vm.CopyFichaCommand.ExecuteAsync(null);
        Assert.Equal("Não deu para copiar agora. Tente de novo.", vm.CopyMessage);
    }

    [Fact]
    public async Task CopiarFicha_MensagemSomeDepoisDe4Segundos()
    {
        var time = new FakeTimeProvider(HomeSamples.Now);
        var vm = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance) { Time = time };
        vm.CopyText = _ => Task.FromResult(true);
        await vm.CopyFichaCommand.ExecuteAsync(null);
        Assert.NotNull(vm.CopyMessage);
        time.Advance(TimeSpan.FromSeconds(3));
        Assert.NotNull(vm.CopyMessage);
        time.Advance(TimeSpan.FromSeconds(1));
        await vm.CopyMessageClear.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Null(vm.CopyMessage);
    }

    // A tela inteira com o tema de verdade, na área da página de 1920 e de 1366 (sem a barra de título e o dock).
    private void Tela(string nome, int w, int h)
    {
        var vm = Vm(HomeSamples.Layout());
        var ready = Ready(vm);
        while (!ready.IsCompleted) Dispatcher.UIThread.RunJobs();
        ready.GetAwaiter().GetResult();

        var janela = new Window { Width = w, Height = h };
        janela.Bind(Window.BackgroundProperty, janela.GetResourceObservable("Afs.Bg"));
        janela.Styles.Add(new FluentTheme());
        janela.Styles.Add(new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") });
        janela.Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") });
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        // As margens da página no programa (28 à esquerda, 22 à direita).
        janela.Content = new Border { Padding = new Thickness(28, 0, 22, 0), Child = new HardwareView { DataContext = vm } };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
    }

    [Fact]
    public Task Pecas_RenderizaNasDuasLarguras() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        Tela("hardware-pecas-1920", 1920, 1040);
        Tela("hardware-pecas-1366", 1366, 768);
    }), TestContext.Current.CancellationToken);
}
