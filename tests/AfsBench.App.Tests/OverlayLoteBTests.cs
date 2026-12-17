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

/// <summary>Lote B do overlay: Laboratório de quadros, Placar de FPS, Tickador e Dock de ícones.</summary>
[Collection("Headless")]
public class OverlayLoteBTests
{
    private static readonly string[] Ids = ["labquadros", "placarfps", "tickador", "dockicones"];

    private static OverlayData Vazio => new("GPU", "CPU", null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null);

    private static OverlayData Extremo => OverlayDataBuilder.Sample with
    {
        GpuName = "AMD Radeon RX 7900 XTX Gaming OC Edition", CpuName = "AMD Ryzen 9 7950X3D 16-Core Processor",
        Fps = 1000, FrameTimeMs = 1.0, GpuLoad = 100, CpuLoad = 100, GpuTemp = 100, CpuTemp = 100, FanRpm = 0,
        RamUsedGb = 128.5, VramUsedGb = 24, VramTotalGb = 24, Recording = TimeSpan.FromMinutes(125),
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
            var janela = Montar(id, Vm(dados));
            var tela = (Control)janela.Content!;
            Assert.True(tela.Bounds.Width > 100 && tela.Bounds.Height > 20, $"{id}/{nome}: {tela.Bounds}");
            Assert.True(tela.Bounds.Width <= 920, $"{id}/{nome}: largura {tela.Bounds.Width}");
            var (bmp, pintados) = MachineArtTests.Renderizar(tela, (int)tela.Bounds.Width, (int)tela.Bounds.Height);
            Assert.True(pintados > 500, $"{id}/{nome}: só {pintados} pixels");
            MachineArtTests.Salvar(bmp, $"overlay-lote-b/{id}-{nome}");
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
            Assert.True(Achar<TextBlock>(tela, "NomeJogo").IsVisible, id);

            vm.Apply(OverlayDataBuilder.Sample, new OverlaySettings { ShowLogo = false, ShowGameName = false });
            Dispatcher.UIThread.RunJobs();
            Assert.False(Achar<TextBlock>(tela, "Logo").IsVisible, id);
            Assert.False(Achar<TextBlock>(tela, "NomeJogo").IsVisible, id);

            vm.Apply(OverlayDataBuilder.Sample, new OverlaySettings { ShowLogo = true, ShowGameName = false });
            Assert.True(Achar<TextBlock>(tela, "Logo").IsVisible, id);
            Assert.False(Achar<TextBlock>(tela, "NomeJogo").IsVisible, id);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task SemJogo_NomeFicaEscondido() => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var id in Ids)
        {
            var janela = Montar(id, Vm(OverlayDataBuilder.Sample with { Game = null }));
            Assert.False(Achar<TextBlock>((Control)janela.Content!, "NomeJogo").IsVisible, id);
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void Textos_Derivados()
    {
        Assert.Equal("11,4 ms", LoteBTextos.TextoMs("88"));
        Assert.Equal("-", LoteBTextos.TextoMs("-"));
        Assert.Equal("REC 00:42", LoteBTextos.Rec("● Gravando 00:42"));
        Assert.Null(LoteBTextos.Rec(null));
    }
}
