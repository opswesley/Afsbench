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

/// <summary>Modelos técnicos do overlay (galeria 3, lote B): Ficha técnica, Painel dividido, Cartão de resultado, Console de dados, Gráfico e números, Boletim técnico, Linha do tempo técnica e Mesa estendida.</summary>
[Collection("Headless")]
public class OverlayTecBTests
{
    private static readonly string[] Ids = ["fichatecnica", "paineldividido", "cartaoresultado", "consoledados", "graficonumeros", "boletimtecnico", "linhatempotec", "mesaestendida"];

    private const string Nota = "Ultra · DLSS Qualidade · RT desligado";

    private static OverlayData Vazio => new("GPU", "CPU", null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null);

    private static OverlayData Extremo => OverlayDataBuilder.Sample with
    {
        GpuName = "AMD Radeon RX 7900 XTX Gaming OC Edition", CpuName = "AMD Ryzen 9 7950X3D 16-Core Processor",
        Fps = 1000, FrameTimeMs = 1.0, GpuLoad = 100, CpuLoad = 100, GpuTemp = 100, CpuTemp = 100, FanRpm = 0,
        GpuHotspot = 105, RamUsedGb = 128.5, VramUsedGb = 24, VramTotalGb = 24, Recording = TimeSpan.FromMinutes(125),
        Stats = new FpsSummary(900, 1000, 1200, 800, 700, TimeSpan.FromSeconds(42)),
        FrameTimes = [1, 1, 1000, double.NaN, double.PositiveInfinity, 1, 5000, 1, 1],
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

    private static Avalonia.Media.LinearGradientBrush Fundo() => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = [new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse("#6FA8DC"), 0), new Avalonia.Media.GradientStop(Avalonia.Media.Color.Parse("#B8A27A"), 1)],
    };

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
            Assert.True(tela.Bounds.Width >= 380 && tela.Bounds.Height > 100, $"{id}/{nome}: {tela.Bounds}");
            Assert.True(tela.Bounds.Width <= 620, $"{id}/{nome}: largura {tela.Bounds.Width}");
            Assert.True(tela.Bounds.Height < 800, $"{id}/{nome}: altura {tela.Bounds.Height}");
            var (bmp, pintados) = MachineArtTests.Renderizar(tela, (int)tela.Bounds.Width, (int)tela.Bounds.Height);
            Assert.True(pintados > 500, $"{id}/{nome}: só {pintados} pixels");
            bmp.Dispose();
            // Para olhar: o mesmo modelo sobre um fundo de jogo claro.
            janela.Content = null;
            var fundo = new Border { Padding = new Thickness(16), Child = tela, Background = Fundo() };
            janela.Content = fundo;
            Dispatcher.UIThread.RunJobs();
            var (arte, _) = MachineArtTests.Renderizar(fundo, (int)fundo.Bounds.Width, (int)fundo.Bounds.Height);
            MachineArtTests.Salvar(arte, $"overlay-tecb/{id}-{nome}");
            arte.Dispose();
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    // A miniatura da galeria: o modelo dentro de um Viewbox. Uma pilha nativa estourada já derrubou o app de verdade aqui,
    // então mede e desenha cada modelo desse jeito com dados de amostra, vazios e extremos (e a miniatura real).
    [Fact]
    public Task Miniatura_MedeEDesenhaDentroDoViewbox() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            foreach (var (nome, dados) in new[] { ("amostra", OverlayDataBuilder.Sample), ("vazio", Vazio), ("extremo", Extremo) })
            {
                var view = OverlayCatalog.Get(id).Create();
                view.DataContext = Vm(dados, nome == "extremo" ? Nota + Nota : "");
                var caixa = new Border { Width = 300, Height = 170, Child = new Viewbox { Stretch = Avalonia.Media.Stretch.Uniform, Child = view } };
                var janela = new Window { Content = caixa, Width = 320, Height = 190 };
                janela.Show();
                Dispatcher.UIThread.RunJobs();
                janela.UpdateLayout();
                var (bmp, pintados) = MachineArtTests.Renderizar(caixa, 300, 170);
                Assert.True(pintados > 300, $"{id}/{nome}: só {pintados} pixels");
                bmp.Dispose();
                janela.Close();
            }
            var thumb = new OverlayThumb { StyleId = id, AccentHex = "#FFC14D" };
            var janelaT = new Window { Content = new Border { Width = 300, Height = 170, Child = thumb }, Width = 320, Height = 190 };
            janelaT.Show();
            Dispatcher.UIThread.RunJobs();
            var (t, pt) = MachineArtTests.Renderizar((Control)janelaT.Content!, 300, 170);
            Assert.True(pt > 300, $"{id}/thumb: só {pt} pixels");
            MachineArtTests.Salvar(t, $"overlay-tecb/thumb-{id}");
            t.Dispose();
            janelaT.Close();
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

    // A configuração aparece onde cada modelo a desenha: linha própria (Ficha, Gráfico) ou junto da resolução no rodapé.
    private static bool ConfigVisivel(string id, Control tela) => id switch
    {
        "fichatecnica" or "graficonumeros" => Achar<TextBlock>(tela, "Config").IsEffectivelyVisible,
        _ => Achar<TextBlock>(tela, "RodapeTxt").IsEffectivelyVisible && Achar<TextBlock>(tela, "RodapeTxt").Text!.Contains(Nota),
    };

    [Fact]
    public Task ConfiguracaoGrafica_VazioEsconde_PreenchidoMostra() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            // Sem jogo: nem resolução nem Hz, então a linha da configuração é a única coisa do rodapé.
            var vm = Vm(OverlayDataBuilder.Sample with { Game = null });
            var janela = Montar(id, vm);
            var tela = (Control)janela.Content!;
            Assert.False(ConfigVisivel(id, tela), $"{id}: sem configuração a linha deve sumir");
            double alturaSem = tela.Bounds.Height;

            vm.GraphicsNote = Nota;
            Dispatcher.UIThread.RunJobs();
            tela.UpdateLayout();
            Assert.True(ConfigVisivel(id, tela), $"{id}: com configuração a linha deve aparecer");
            Assert.True(tela.Bounds.Height > alturaSem, $"{id}: a configuração deveria aumentar o cartão");

            vm.GraphicsNote = "";
            Dispatcher.UIThread.RunJobs();
            tela.UpdateLayout();
            Assert.False(ConfigVisivel(id, tela), $"{id}: apagar a configuração esconde de novo");
            Assert.Equal(alturaSem, tela.Bounds.Height);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task SemResolucaoENemConfig_RodapeSome() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var janela = Montar(id, Vm(OverlayDataBuilder.Sample with { Game = null }));
            var tela = (Control)janela.Content!;
            Assert.False(Achar<Control>(tela, id == "fichatecnica" ? "Ident" : "Rodape").IsEffectivelyVisible, id);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Ficha_ResolucaoEHzSomemSozinhos() => TileTests.Sessao.Dispatch(() =>
    {
        var janela = Montar("fichatecnica", Vm(OverlayDataBuilder.Sample with { Game = new GameInfo("x", "Jogo", 1920, 1080, null) }));
        var tela = (Control)janela.Content!;
        Assert.True(Achar<Control>(tela, "LinhaRes").IsEffectivelyVisible);
        Assert.False(Achar<Control>(tela, "LinhaHz").IsEffectivelyVisible);
        janela.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Gravando_MostraRec() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var vm = Vm(OverlayDataBuilder.Sample with { Recording = null });
            var janela = Montar(id, vm);
            var tela = (Control)janela.Content!;
            Assert.False(Achar<TextBlock>(tela, "Rec").IsVisible, id);
            vm.Apply(OverlayDataBuilder.Sample with { Recording = TimeSpan.FromSeconds(42) }, new OverlaySettings());
            Dispatcher.UIThread.RunJobs();
            Assert.True(Achar<TextBlock>(tela, "Rec").IsVisible, id);
            Assert.Equal("REC 00:42", Achar<TextBlock>(tela, "Rec").Text);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Textos_Derivados()
    {
        var vm = Vm(OverlayDataBuilder.Sample);
        Assert.Equal("-", TecBTextos.Junta(" · ", "-", null, ""));
        Assert.Equal("96 · 171", TecBTextos.Junta(" · ", "96", "-", "171"));
        Assert.Contains(" · ", TecBTextos.Mmm(vm));
        Assert.EndsWith(" °C", TecBTextos.TempHot(vm));
        Assert.Equal("-", TecBTextos.TempHot(Vm(Vazio)));
        Assert.Equal("-", TecBTextos.Ram(Vm(Vazio)));
    }

    [Fact]
    public void Grafico_SoDesenhaComDoisPontosFinitos()
    {
        var tam = new Size(300, 80);
        Assert.Empty(TecBGrafico.Pontos(null, tam));
        Assert.Empty(TecBGrafico.Pontos([7], tam));
        Assert.Empty(TecBGrafico.Pontos([7, double.NaN], tam));
        Assert.Empty(TecBGrafico.Pontos([7, 8], new Size(0, 80)));
        Assert.Empty(TecBGrafico.Pontos([7, 8], new Size(double.PositiveInfinity, 80)));
        var pontos = TecBGrafico.Pontos([7, 7, 20, 7], tam);
        Assert.Equal(4, pontos.Count);
        Assert.Equal(0, pontos[0].X);
        Assert.Equal(300, pontos[3].X);
        Assert.True(pontos[2].Y < pontos[1].Y, "o quadro mais demorado fica mais alto");
        Assert.All(TecBGrafico.Pontos([1, 1e300, -1e300, 5], tam), p => Assert.True(p.Y >= 0 && p.Y <= 80 && double.IsFinite(p.X)));
        Assert.True(TecBGrafico.Pontos(Enumerable.Range(0, 5000).Select(i => (double)i).ToList(), tam).Count <= 160);
    }
}
