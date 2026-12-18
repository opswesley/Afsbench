using AfsBench.App.Overlay;
using AfsBench.App.Overlay.Styles;
using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

/// <summary>Oito modelos técnicos do lote 4A: tabela, analisador de quadros, placa, processador, sistema, tendências, colunas e faixa.</summary>
[Collection("Headless")]
public class OverlayTecAATests
{
    private static readonly string[] Ids =
        ["tabeladesempenho", "analisadorquadros", "placadetalhe", "cpudetalhe", "sistemacompleto", "monitortendencias", "relatoriocolunas", "faixatecnica"];

    private static OverlayData Vazio => new("GPU", "CPU", null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null);

    private static OverlayData Extremo => OverlayDataBuilder.Sample with
    {
        GpuName = "NVIDIA GeForce RTX 5090 Founders Edition Gaming OC", CpuName = "AMD RYZEN THREADRIPPER PRO 7995WX 96-Core Processor",
        Fps = 1000, FrameTimeMs = 1.0, GpuLoad = 100, CpuLoad = 100, GpuTemp = 100, CpuTemp = 100, FanRpm = 0,
        GpuHotspot = 100, GpuPower = 575, GpuClock = 3300, CpuClockGhz = 5.7,
        RamUsedGb = 128.5, RamLoad = 100, VramUsedGb = 32, VramTotalGb = 32, Recording = TimeSpan.FromMinutes(125),
        CoreLoads = Enumerable.Repeat(100.0, 96).ToArray(),
        FrameTimes = Enumerable.Range(0, 600).Select(i => i % 7 == 0 ? 1e300 : i % 5 == 0 ? double.NaN : i % 11 == 0 ? double.PositiveInfinity : 500.0 + i).ToArray(),
        Stats = new FpsSummary(900, 1000, 1200, 800, 700, TimeSpan.FromSeconds(42)),
        Game = new GameInfo("x", "Um jogo com um nome absurdamente comprido para testar o corte do texto no overlay", 3840, 2160, 240),
    };

    private static OverlayData ComQuadros => OverlayDataBuilder.Sample with
    {
        FrameTimes = Enumerable.Range(0, 60).Select(i => 6.0 + (i % 9) * 0.5 + (i == 40 ? 7 : 0)).ToArray(),
        CoreLoads = [62, 48, 71, 35, 55, 28, 44, 39, 66, 31, 52, 24, 47, 36, 58, 41],
    };

    private static OverlayViewModel Vm(OverlayData d, OverlaySettings? s = null)
    {
        var vm = new OverlayViewModel();
        vm.Apply(d, s ?? new OverlaySettings());
        return vm;
    }

    /// <summary>Aplica várias leituras com variação, para os históricos (minigráficos) terem uma linha de verdade.</summary>
    private static void Encher(OverlayViewModel vm, OverlayData d)
    {
        if (d.Fps is not { } fps) return;
        for (int i = 0; i < 40; i++)
            vm.Apply(d with { Fps = fps + (i % 7) * 5, GpuTemp = d.GpuTemp + (i % 5), GpuLoad = Math.Min(100, (d.GpuLoad ?? 0) + (i % 9)), GpuPower = d.GpuPower + (i % 6) * 4, VramUsedGb = d.VramUsedGb + (i % 4) * 0.1 }, new OverlaySettings());
    }

    private static Window Montar(string id, OverlayViewModel vm)
    {
        var tela = OverlayCatalog.Get(id).Create();
        tela.DataContext = vm;
        var janela = new Window { Content = tela, Background = Avalonia.Media.Brushes.SlateGray, SizeToContent = SizeToContent.WidthAndHeight };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        return janela;
    }

    private static T Achar<T>(Control raiz, string nome) where T : Control =>
        raiz.GetVisualDescendants().OfType<T>().First(c => c.Name == nome);

    [Fact]
    public Task Telas_MedemSemQuebrar_NosTresCenarios() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        foreach (var (nome, dados) in new[] { ("amostra", ComQuadros), ("vazio", Vazio), ("extremo", Extremo) })
        {
            var vm = Vm(dados);
            Encher(vm, dados);
            var janela = Montar(id, vm);
            var tela = (Control)janela.Content!;
            Assert.True(tela.Bounds.Width > 100 && tela.Bounds.Height > 20, $"{id}/{nome}: {tela.Bounds}");
            Assert.True(tela.Bounds.Width <= 1020, $"{id}/{nome}: largura {tela.Bounds.Width}");
            var (bmp, pintados) = MachineArtTests.Renderizar(tela, (int)tela.Bounds.Width, (int)tela.Bounds.Height);
            Assert.True(pintados > 500, $"{id}/{nome}: só {pintados} pixels");
            MachineArtTests.Salvar(bmp, $"overlay-tec-aa/{id}-{nome}");
            bmp.Dispose();
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Miniatura_DaGaleria_RenderizaDentroDoViewbox() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        foreach (var (nome, dados) in new[] { ("amostra", ComQuadros), ("vazio", Vazio), ("extremo", Extremo) })
        {
            // Mesmo caminho do seletor: OverlayThumb com a amostra, dentro de um Viewbox. Aqui também com os dados difíceis.
            var thumb = new OverlayThumb { StyleId = id, AccentHex = OverlaySettings.DefaultAccent };
            var viewbox = (Viewbox)thumb.Child!;
            var vm = Vm(dados);
            Encher(vm, dados);
            ((Control)viewbox.Child!).DataContext = vm;
            var caixa = new Border { Width = 320, Height = 180, Child = thumb };
            var janela = new Window { Content = caixa, Width = 340, Height = 200 };
            janela.Show();
            Dispatcher.UIThread.RunJobs();
            caixa.Measure(new Size(320, 180));
            caixa.Arrange(new Rect(0, 0, 320, 180));
            Assert.True(viewbox.Bounds.Width > 20, $"{id}/{nome}: viewbox {viewbox.Bounds}");
            var (bmp, pintados) = MachineArtTests.Renderizar(caixa, 320, 180);
            Assert.True(pintados > 300, $"{id}/{nome}: miniatura com só {pintados} pixels");
            MachineArtTests.Salvar(bmp, $"overlay-tec-aa/miniatura-{id}-{nome}");
            bmp.Dispose();
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Opcoes_EscondemNomeDoJogoELogo() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var vm = Vm(OverlayDataBuilder.Sample);
            var janela = Montar(id, vm);
            var tela = (Control)janela.Content!;
            Assert.True(Achar<TextBlock>(tela, "Logo").IsVisible, id);
            Assert.True(Achar<TextBlock>(tela, "GameName").IsVisible, id);

            vm.Apply(OverlayDataBuilder.Sample, new OverlaySettings { ShowLogo = false, ShowGameName = false });
            Dispatcher.UIThread.RunJobs();
            Assert.False(Achar<TextBlock>(tela, "Logo").IsVisible, id);
            Assert.False(Achar<TextBlock>(tela, "GameName").IsVisible, id);

            vm.Apply(OverlayDataBuilder.Sample, new OverlaySettings { ShowLogo = true, ShowGameName = false });
            Assert.True(Achar<TextBlock>(tela, "Logo").IsVisible, id);
            Assert.False(Achar<TextBlock>(tela, "GameName").IsVisible, id);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task SemJogo_NomeFicaEscondido() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var janela = Montar(id, Vm(OverlayDataBuilder.Sample with { Game = null }));
            Assert.False(Achar<TextBlock>((Control)janela.Content!, "GameName").IsVisible, id);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task ConfiguracaoGrafica_VazioEscondeALinhaSemVao() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var vm = Vm(OverlayDataBuilder.Sample);
            var janela = Montar(id, vm);
            var tela = (Control)janela.Content!;
            var linha = Achar<TextBlock>(tela, "GraphicsNote");
            Assert.False(linha.IsVisible, $"{id}: vazia deveria sumir");
            tela.Measure(Size.Infinity);
            var semNota = tela.DesiredSize;

            vm.GraphicsNote = "Ultra · DLSS Qualidade · RT desligado";
            Dispatcher.UIThread.RunJobs();
            tela.Measure(Size.Infinity);
            Assert.True(linha.IsVisible, id);
            Assert.True(tela.DesiredSize.Height > semNota.Height, $"{id}: a linha deveria ocupar espaço");

            vm.GraphicsNote = "";
            Dispatcher.UIThread.RunJobs();
            tela.Measure(Size.Infinity);
            Assert.False(linha.IsVisible, id);
            Assert.Equal(semNota, tela.DesiredSize);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Cabecalho_SomeInteiroSemNadaParaMostrar() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var vm = Vm(OverlayDataBuilder.Sample);
            var janela = Montar(id, vm);
            var tela = (Control)janela.Content!;
            var cab = tela.GetVisualDescendants().OfType<TecCabecalho>().Single();
            Assert.True(cab.IsVisible, id);
            vm.Apply(OverlayDataBuilder.Sample, new OverlaySettings { ShowLogo = false, ShowGameName = false });
            Dispatcher.UIThread.RunJobs();
            Assert.False(cab.IsVisible, id);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Gravacao_AparecePeloTexto() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var janela = Montar(id, Vm(OverlayDataBuilder.Sample with { Recording = TimeSpan.FromSeconds(42) }));
            var rec = Achar<TextBlock>((Control)janela.Content!, "Recording");
            Assert.True(rec.IsVisible, id);
            Assert.Equal("REC 00:42", rec.Text);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task SemGravacao_LinhaDeGravacaoSome() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var janela = Montar(id, Vm(OverlayDataBuilder.Sample));
            Assert.False(Achar<TextBlock>((Control)janela.Content!, "Recording").IsVisible, id);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void TecGrafico_Pontos_AguentaValoresAbsurdos()
    {
        double[] ruim = [double.NaN, double.PositiveInfinity, double.NegativeInfinity, 1e300, -1e300, 5, 6];
        var p = TecGrafico.Pontos(ruim, 10, double.NaN, new Size(200, 50));
        Assert.All(p, pt => { Assert.True(double.IsFinite(pt.X) && double.IsFinite(pt.Y)); Assert.InRange(pt.Y, -0.001, 50.001); });
        Assert.Empty(TecGrafico.Pontos(ruim, 10, 16, new Size(double.NaN, 50)));
        Assert.Empty(TecGrafico.Pontos(ruim, 10, 16, new Size(0, 0)));
        Assert.Empty(TecGrafico.Pontos(null, 10, 16, new Size(200, 50)));
        Assert.Empty(TecGrafico.Pontos([], 10, 16, new Size(200, 50)));
        Assert.True(TecGrafico.Pontos(Enumerable.Range(0, 5000).Select(i => (double)i).ToArray(), 10, double.NaN, new Size(200, 50)).Count <= 240);
        // Eixo fixo: um valor acima do teto fica preso no topo.
        var preso = TecGrafico.Pontos([1, 100], 10, 16, new Size(200, 50));
        Assert.True(preso[1].Y < preso[0].Y);
    }

    [Fact]
    public void TecNucleos_Fracoes_AgrupaEPrende()
    {
        Assert.Empty(TecNucleos.Fracoes(null));
        Assert.Empty(TecNucleos.Fracoes([]));
        Assert.Equal(16, TecNucleos.Fracoes(Enumerable.Repeat(50.0, 96).ToArray()).Count);
        Assert.Equal(4, TecNucleos.Fracoes([10, 20, 30, 40]).Count);
        Assert.All(TecNucleos.Fracoes([double.NaN, 500, -20, double.PositiveInfinity]), f => Assert.InRange(f, 0, 1));
    }

    [Fact]
    public void TecTextos_TetoEixo_FicaEntre8e400()
    {
        Assert.Equal(8, TecTextos.TetoEixo(null));
        Assert.Equal(16, TecTextos.TetoEixo([5, 14.1]));
        Assert.Equal(400, TecTextos.TetoEixo([1e300, double.NaN]));
        Assert.Equal("7,0", TecTextos.MsSemUnidade("7,0 ms"));
        Assert.Equal("11,4", TecTextos.Ms("88"));
        Assert.Equal("-", TecTextos.Ms("-"));
        Assert.Equal("GB", TecTextos.UnidadeVram(" / 12 GB"));
    }
}
