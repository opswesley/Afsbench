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

/// <summary>Rodada 2, lote A do overlay: Linha do tempo, Boletim, Relatório completo, Ficha do jogo e Planilha.</summary>
[Collection("Headless")]
public class OverlayR2ATests
{
    private static readonly string[] Ids = ["linhatempo", "boletim", "relatorio", "ficha", "planilha"];

    private const string Nota = "Ultra · DLSS Qualidade · RT desligado";

    private static OverlayData Vazio => new("GPU", "CPU", null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null);

    private static OverlayData Extremo => OverlayDataBuilder.Sample with
    {
        GpuName = "AMD Radeon RX 7900 XTX Gaming OC Edition", CpuName = "AMD Ryzen 9 7950X3D 16-Core Processor",
        Fps = 1000, FrameTimeMs = 1.0, GpuLoad = 100, CpuLoad = 100, GpuTemp = 100, CpuTemp = 100, FanRpm = 0,
        GpuHotspot = 105, RamUsedGb = 128.5, VramUsedGb = 24, VramTotalGb = 24, Recording = TimeSpan.FromMinutes(125),
        Stats = new FpsSummary(900, 1000, 1200, 800, 700, TimeSpan.FromSeconds(42)),
        Game = new GameInfo("x", "Um jogo com um nome absurdamente comprido para testar o corte do texto no overlay", 3840, 2160, 240),
    };

    private static OverlayViewModel Vm(OverlayData d, string nota = "", OverlaySettings? s = null)
    {
        var vm = new OverlayViewModel();
        vm.Apply(d, s ?? new OverlaySettings());
        vm.GraphicsNote = nota;
        return vm;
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
    public Task Telas_MedemSemQuebrar_NosCenarios() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        foreach (var (nome, dados, nota) in new[]
        {
            ("amostra", OverlayDataBuilder.Sample, ""),
            ("amostra-config", OverlayDataBuilder.Sample, Nota),
            ("vazio", Vazio, ""),
            ("extremo", Extremo, "Ultra · DLSS Desempenho · RT Ultra · Quadros gerados · Texturas altíssimas · Sombras altas · Reflexos"),
        })
        {
            var janela = Montar(id, Vm(dados, nota));
            var tela = (Control)janela.Content!;
            Assert.True(tela.Bounds.Width > 300 && tela.Bounds.Height > 100, $"{id}/{nome}: {tela.Bounds}");
            Assert.True(tela.Bounds.Width <= 560, $"{id}/{nome}: largura {tela.Bounds.Width}");
            var (bmp, pintados) = MachineArtTests.Renderizar(tela, (int)tela.Bounds.Width, (int)tela.Bounds.Height);
            Assert.True(pintados > 500, $"{id}/{nome}: só {pintados} pixels");
            bmp.Dispose();
            // Para olhar: o mesmo modelo sobre um fundo de jogo claro (os modelos translúcidos não se leem sobre o vazio).
            janela.Content = null;
            var fundo = new Border
            {
                Padding = new Thickness(16), Child = tela,
                Background = new Avalonia.Media.LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                    GradientStops = [new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse("#6FA8DC"), 0), new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse("#B8A27A"), 1)],
                },
            };
            janela.Content = fundo;
            Dispatcher.UIThread.RunJobs();
            var (arte, _) = MachineArtTests.Renderizar(fundo, (int)fundo.Bounds.Width, (int)fundo.Bounds.Height);
            MachineArtTests.Salvar(arte, $"overlay-r2a/{id}-{nome}");
            arte.Dispose();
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
            Assert.True(Achar<Control>(tela, "Logo").IsVisible, id);
            Assert.True(Achar<TextBlock>(tela, "GameName").IsVisible, id);

            vm.Apply(OverlayDataBuilder.Sample, new OverlaySettings { ShowLogo = false, ShowGameName = false });
            Dispatcher.UIThread.RunJobs();
            Assert.False(Achar<Control>(tela, "Logo").IsVisible, id);
            Assert.False(Achar<TextBlock>(tela, "GameName").IsVisible, id);

            vm.Apply(OverlayDataBuilder.Sample, new OverlaySettings { ShowLogo = true, ShowGameName = false });
            Assert.True(Achar<Control>(tela, "Logo").IsVisible, id);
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

    // A configuração gráfica aparece onde cada modelo a desenha: uma linha própria (Relatório, Ficha, Planilha)
    // ou no rodapé junto da resolução (Linha do tempo, Boletim). O cartão cresce só onde a linha é nova.
    private static bool ConfigVisivel(string id, Control tela) => id switch
    {
        "relatorio" or "ficha" => Achar<TextBlock>(tela, "Config").IsEffectivelyVisible,
        "planilha" => Achar<Control>(tela, "LinhaConfig").IsEffectivelyVisible,
        _ => Achar<TextBlock>(tela, "RodapeTxt").IsEffectivelyVisible && Achar<TextBlock>(tela, "RodapeTxt").Text!.Contains(Nota),
    };

    [Fact]
    public Task ConfiguracaoGrafica_VazioEsconde_PreenchidoMostra() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var vm = Vm(OverlayDataBuilder.Sample);
            var janela = Montar(id, vm);
            var tela = (Control)janela.Content!;
            Assert.False(ConfigVisivel(id, tela), $"{id}: sem configuração a linha deve sumir");
            double alturaSem = tela.Bounds.Height;

            vm.GraphicsNote = Nota;
            Dispatcher.UIThread.RunJobs();
            tela.UpdateLayout();
            Assert.True(ConfigVisivel(id, tela), $"{id}: com configuração a linha deve aparecer");
            Assert.True(tela.Bounds.Height > alturaSem || id is "ficha" or "linhatempo" or "boletim", $"{id}: a configuração deveria aumentar o cartão");

            vm.GraphicsNote = "";
            Dispatcher.UIThread.RunJobs();
            Assert.False(ConfigVisivel(id, tela), $"{id}: apagar a configuração esconde de novo");
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task SemResolucaoENemConfig_RodapeEBlocoSomem() => TileTests.Sessao.Dispatch(() =>
    {
        var semJogo = OverlayDataBuilder.Sample with { Game = null };
        foreach (var id in new[] { "linhatempo", "boletim" })
        {
            var janela = Montar(id, Vm(semJogo));
            Assert.False(Achar<TextBlock>((Control)janela.Content!, "RodapeTxt").IsEffectivelyVisible, id);
            janela.Close();
        }
        var ficha = Montar("ficha", Vm(semJogo));
        Assert.False(Achar<Border>((Control)ficha.Content!, "Cfg").IsEffectivelyVisible);
        ficha.Close();
        var relatorio = Montar("relatorio", Vm(semJogo));
        Assert.False(Achar<Border>((Control)relatorio.Content!, "SecaoSistema").IsEffectivelyVisible);
        relatorio.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Textos_Derivados()
    {
        Assert.Equal(("2560×1440", "1440p", "165 HZ"), R2ATextos.Partes("2560×1440 · 165 HZ"));
        Assert.Equal(("1920×1080", "1080p", ""), R2ATextos.Partes("1920×1080"));
        Assert.Equal(("", "", ""), R2ATextos.Partes(""));
        Assert.Equal("-", R2ATextos.Com("-", "°C"));
        Assert.Equal("74°C", R2ATextos.Com("74", "°C"));
    }

    [Fact]
    public void LinhaDoTempo_PontosSeguemOsQuadros()
    {
        Assert.Empty(LinhaTempoGrafico.Pontos(null, new Size(300, 80)));
        var pontos = LinhaTempoGrafico.Pontos([7, 7, 20, 7], new Size(300, 80));
        Assert.Equal(4, pontos.Count);
        Assert.Equal(0, pontos[0].X);
        Assert.Equal(300, pontos[3].X);
        Assert.True(pontos[2].Y < pontos[1].Y, "o quadro mais demorado fica mais alto");
    }
}
