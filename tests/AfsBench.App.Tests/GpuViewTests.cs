using AfsBench.App.Controls;
using AfsBench.App.Controls.Art;
using AfsBench.App.Presentation;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

/// <summary>Hardware > Placa de vídeo: a tela inteira com a RTX 5060 do Lucas (placa falsa), nas duas larguras.</summary>
[Collection("Headless")]
public sealed class GpuViewTests
{
    private const string Gpu = "NVIDIA GeForce RTX 5060";
    private static readonly GpuInfo Rtx5060 = new(Gpu, @"PCI\VEN_10DE&DEV_2D05&SUBSYS_51761462&REV_A1", 8L << 30, "32.0.16.1088", new DateOnly(2026, 7, 22));

    private static SensorReading R(string name, SensorKind kind, string unit, double? v) =>
        new($"/gpu-nvidia/0/{kind}/{name}", "/gpu-nvidia/0", Gpu, "GPU", kind, name, v, unit);

    private static SensorSnapshot Leitura(double uso, double temp, double mem, double clock, double watts, double rpm) => new(DateTimeOffset.Now,
    [
        R("GPU Core", SensorKind.Load, "%", uso),
        R("GPU Core", SensorKind.Temperature, "°C", temp),
        R("GPU Memory Junction", SensorKind.Temperature, "°C", mem),
        R("GPU Core", SensorKind.Clock, "MHz", clock),
        R("GPU Package", SensorKind.Power, "W", watts),
        R("GPU Fan", SensorKind.Fan, "RPM", rpm),
        R("GPU Memory Used", SensorKind.SmallData, "MB", 1946),
        R("GPU Memory Total", SensorKind.SmallData, "MB", 8151),
    ]);

    /// <summary>
    /// 2 minutos de leituras: parada, um jogo pesado no meio (o consumo encosta no limite do Equilibrado, 131 W, e não
    /// passa) e parada de novo. Termina nos valores do modelo: 6%, 51 °C, 56 °C, 2.610 MHz, 21 W e 1.150 RPM.
    /// </summary>
    internal static (GpuViewModel Vm, FakeGpuTuner Placa) Vm()
    {
        var placa = new FakeGpuTuner(GpuTuningViewModelTests.Rtx5060, 130_500);
        var tuning = new GpuTuningViewModel(() => placa, () => false, _ => { });
        tuning.Refresh();
        var inv = Samples.Inventory() with { Gpus = [Rtx5060] };
        var vm = new GpuViewModel(() => inv, _ => new GpuCapabilities("RTX 5060", 8L << 30, "12_2 (DirectX 12 Ultimate)", "DXR 1.1", "Tem"),
            () => new NvmlDetails(4, 8, 5, 8, 130.5, 145, "98.06.1F.00.9A", 3090, 14001), a => a()) { Tuning = tuning };
        var sorte = new Random(7);
        double w = 20;
        for (var i = 0; i < GpuViewModel.PowerPoints; i++)
        {
            var jogo = i is > 40 and < 95;
            w += (sorte.NextDouble() - 0.5) * 14 + ((jogo ? 127 : 22) - w) * 0.18;
            w = Math.Clamp(w, 9, 130.5);
            var final = i == GpuViewModel.PowerPoints - 1;
            vm.Add(final ? Leitura(6, 51, 56, 2610, 21, 1150)
                : Leitura(jogo ? 92 + sorte.Next(7) : 4 + sorte.Next(5), jogo ? 66 + sorte.Next(4) : 50, jogo ? 72 : 56,
                    jogo ? 2580 + sorte.Next(40) : 2610, w, jogo ? 1780 : 1150));
        }
        Assert.True(SpinWait.SpinUntil(() => vm.Sections.Count > 0, 10_000), "a ficha não carregou");
        return (vm, placa);
    }

    [Fact]
    public void Vm_Rtx5060_QuadrosEFicha()
    {
        var (vm, placa) = Vm();
        Assert.Equal(("RTX 5060", "NVIDIA GeForce, 8 GB"), (vm.ShortName, vm.Brand));
        Assert.Equal(("6", "51", "56", "2.610", "21", "1.150"), (vm.LoadValue, vm.TempValue, vm.HotspotValue, vm.ClockValue, vm.PowerValue, vm.FanValue));
        Assert.Equal("Memória", vm.HotspotLabel);
        Assert.Equal("VRAM em uso 1,9 de 8 GB", vm.VramSub);
        Assert.Equal(GpuViewModel.PowerPoints, vm.PowerHistory.Count);
        Assert.Equal(GpuViewModel.SparkPoints, vm.PowerSpark.Count);
        Assert.Equal(21, vm.PowerHistory.Last);
        Assert.All(vm.PowerHistory, v => Assert.True(v <= 130.5));
        Assert.Equal("Em uso: Equilibrado, 131 W", vm.Tuning!.InUseText);
        Assert.Empty(placa.Applied);
    }

    [Fact]
    public void RollingSeries_AnelFixo_SemListaNova()
    {
        var s = new RollingSeries(3);
        var avisos = 0;
        s.CollectionChanged += (_, _) => avisos++;
        s.Push(1);
        s.Push(double.NaN);
        s.Push(3);
        s.Push(4);
        Assert.Equal([null, 3, 4], s);
        Assert.Equal(3, s.Count);
        Assert.Equal(4, s.Last);
        Assert.Equal(4, avisos);
        Assert.Throws<ArgumentOutOfRangeException>(() => s[3]);
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 5060", 8L << 30, "RTX 5060", "NVIDIA GeForce, 8 GB")]
    [InlineData("AMD Radeon RX 7600", 8L << 30, "RX 7600", "AMD Radeon, 8 GB")]
    [InlineData("Intel(R) UHD Graphics 630", null, "UHD Graphics 630", "Intel")]
    [InlineData(null, null, "Placa de vídeo", null)]
    public void NomeCurto_EMarca(string? nome, long? vram, string curto, string? marca) =>
        Assert.Equal((curto, marca), GpuViewModel.SplitName(nome, vram));

    /// <summary>Altura útil da página no programa em 1920x1040: 1040 - 44 (barra de título) - 61 (título e abas) - 92 (dock).</summary>
    internal const int AlturaUtil1920 = 843;

    /// <summary>
    /// Monta o programa de verdade (ShellView) na aba Hardware > Placa de vídeo, com o tema, os ícones e os estilos no
    /// nível do aplicativo como no App.axaml, e devolve a janela já desenhada.
    /// </summary>
    private static (ShellView Janela, GpuView View, ContentControl Pagina) Shell(GpuViewModel vm, int w, int h, TempPaths temp)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => true, hw, new SensorsViewModel(a => a()), gpu: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Hardware");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Placa de vídeo");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<GpuViewModel>((_, _) => new GpuView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var view = janela.GetVisualDescendants().OfType<GpuView>().Single();
        var pagina = janela.GetVisualDescendants().OfType<ContentControl>().First(c => c.Content is GpuViewModel);
        return (janela, view, pagina);
    }

    private static void Tela(GpuViewModel vm, string nome, int w, int h, int colunas, bool cabe, TempPaths temp)
    {
        var (janela, view, pagina) = Shell(vm, w, h, temp);
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");

        // A página enche a altura útil e os quadros se arrumam pela largura.
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var root = view.FindControl<Grid>("Root")!;
        Assert.True(root.Bounds.Height >= scroll.Viewport.Height - 8 - 1, $"{nome}: a página tem {root.Bounds.Height} de {scroll.Viewport.Height}");
        Assert.Equal(colunas, view.LiveColumns);
        Assert.Equal(cabe, view.FitsHeight);

        // Em 1920 a página não rola e o Aplicar e o Voltar ao padrão ficam dentro da área visível.
        var baixo = pagina.TranslatePoint(new Point(0, pagina.Bounds.Height), janela)!.Value.Y;
        var aplicar = view.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("rprimary"));
        var voltar = view.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("soft"));
        if (cabe)
        {
            Assert.Equal(AlturaUtil1920, pagina.Bounds.Height, 0.5);
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            foreach (var b in new[] { aplicar, voltar })
            {
                var y = b.TranslatePoint(new Point(0, b.Bounds.Height), janela)!.Value.Y;
                Assert.True(b.IsEffectivelyVisible && y <= baixo, $"{nome}: botão termina em {y}, a página em {baixo}");
            }
            // A ficha rola dentro do cartão dela.
            var ficha = view.FindControl<ScrollViewer>("FichaScroll")!;
            Assert.True(ficha.Extent.Height > ficha.Viewport.Height, $"{nome}: a ficha coube sem rolar?");
        }

        // Os quadros ao vivo usam o número menor do modelo (28), não o de 52 do Tile.
        var tiles = view.GetVisualDescendants().OfType<Tile>().ToList();
        Assert.Equal(6, tiles.Count);
        var numero = tiles[3].GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "PART_Value");
        Assert.Equal(28, numero.FontSize);
        Assert.Equal("2.610", numero.Text);

        // O Parrudo fica apagado nesta placa (o máximo é o padrão).
        var paradas = view.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("stop")).ToList();
        Assert.Equal(4, paradas.Count);
        Assert.False(paradas[3].IsEffectivelyEnabled);
        Assert.True(paradas[1].IsEffectivelyEnabled);
        // As paradas ficam em ordem na linha, sem sair da página.
        var xs = paradas.Select(p => p.TranslatePoint(new Point(p.Bounds.Width / 2, 0), view)!.Value.X).ToList();
        Assert.True(xs.SequenceEqual(xs.Order()), $"{nome}: paradas fora de ordem");
        Assert.All(paradas, p => Assert.True(p.TranslatePoint(new Point(0, 0), view)!.Value.X >= 0));

        // O gráfico e as linhas escutam os anéis só enquanto estão na tela.
        var grafico = view.GetVisualDescendants().OfType<PowerChart>().Single();
        Assert.Equal(1, grafico.AssinaturasAtivas);
        Assert.Equal(1, vm.PowerHistory.Listeners);
        Assert.True(grafico.Bounds.Height >= 140, $"{nome}: gráfico com {grafico.Bounds.Height}");
        var art = view.GetVisualDescendants().OfType<GpuArt>().Single();
        Assert.True(art.Girando);

        // A caneta do gráfico é guardada: uma leitura nova redesenha sem criar outra.
        var caneta = grafico.CanetaAtual;
        Assert.NotNull(caneta);
        MachineArtTests.Renderizar(janela, w, h).Bmp.Dispose();
        Assert.Same(caneta, grafico.CanetaAtual);

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();

        // Saiu da tela: ninguém mais escuta, e a ventoinha para.
        Assert.Equal(0, grafico.AssinaturasAtivas);
        Assert.Equal(0, vm.PowerHistory.Listeners);
        Assert.Equal(0, vm.PowerSpark.Listeners);
        Assert.False(art.Girando);
    }

    [Fact]
    public Task PlacaDeVideo_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        // Como no App.axaml: ícones, Fluent e o Rework no nível do aplicativo (a janela do programa os usa ao montar).
        var app = Application.Current!;
        var icones = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") };
        var fluent = new FluentTheme();
        var rework = new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") };
        app.Resources.MergedDictionaries.Add(icones);
        app.Styles.Add(fluent);
        app.Styles.Add(rework);
        using var temp = new TempPaths();
        try
        {
            var (vm, placa) = Vm();
            Tela(vm, "placa-video-1920", 1920, 1040, 6, cabe: true, temp);
            Tela(vm, "placa-video-1366", 1366, 768, 3, cabe: false, temp);
            Assert.Empty(placa.Applied);
        }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);
}
