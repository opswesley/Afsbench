using AfsBench.App.Overlay;
using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

/// <summary>Rodada 2, lote B: modelos de marca (GeForce painel e faixa, Ryzen painel e faixa, Radeon painel).</summary>
[Collection("Headless")]
public class OverlayR2BTests
{
    private static readonly string[] Ids = ["geforcepainel", "geforcefaixa", "ryzenpainel", "ryzenfaixa", "radeonpainel"];

    private static OverlayData Vazio => new("GPU", "CPU", null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null);

    private static OverlayData Extremo => OverlayDataBuilder.Sample with
    {
        GpuName = "NVIDIA GeForce RTX 5090 Founders Edition Gaming OC", CpuName = "AMD RYZEN THREADRIPPER PRO 7995WX 96-Core Processor",
        Fps = 1000, FrameTimeMs = 1.0, GpuLoad = 100, CpuLoad = 100, GpuTemp = 100, CpuTemp = 100, FanRpm = 0,
        GpuHotspot = 100, GpuPower = 575, GpuClock = 3300, CpuClockGhz = 5.7,
        RamUsedGb = 128.5, RamLoad = 100, VramUsedGb = 32, VramTotalGb = 32, Recording = TimeSpan.FromMinutes(125),
        CoreLoads = Enumerable.Repeat(100.0, 96).ToArray(),
        Stats = new FpsSummary(900, 1000, 1200, 800, 700, TimeSpan.FromSeconds(42)),
        Game = new GameInfo("x", "Um jogo com um nome absurdamente comprido para testar o corte do texto no overlay", 3840, 2160, 240),
    };

    private static OverlayViewModel Vm(OverlayData d, OverlaySettings? s = null)
    {
        var vm = new OverlayViewModel();
        vm.Apply(d, s ?? new OverlaySettings());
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
    public Task Telas_MedemSemQuebrar_NosTresCenarios() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        foreach (var (nome, dados) in new[] { ("amostra", OverlayDataBuilder.Sample), ("vazio", Vazio), ("extremo", Extremo) })
        {
            var janela = Montar(id, Vm(dados, new OverlaySettings { }));
            var tela = (Control)janela.Content!;
            Assert.True(tela.Bounds.Width > 100 && tela.Bounds.Height > 20, $"{id}/{nome}: {tela.Bounds}");
            Assert.True(tela.Bounds.Width <= 980, $"{id}/{nome}: largura {tela.Bounds.Width}");
            var (bmp, pintados) = MachineArtTests.Renderizar(tela, (int)tela.Bounds.Width, (int)tela.Bounds.Height);
            Assert.True(pintados > 500, $"{id}/{nome}: só {pintados} pixels");
            MachineArtTests.Salvar(bmp, $"overlay-r2-b/{id}-{nome}");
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
            Assert.True(id.EndsWith("faixa") || tela.DesiredSize.Height > semNota.Height, $"{id}: a linha deveria ocupar espaço");

            vm.GraphicsNote = "";
            Dispatcher.UIThread.RunJobs();
            tela.Measure(Size.Infinity);
            Assert.False(linha.IsVisible, id);
            Assert.Equal(semNota, tela.DesiredSize);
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
}
