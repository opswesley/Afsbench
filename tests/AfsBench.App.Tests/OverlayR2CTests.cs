using AfsBench.App.Overlay;
using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

/// <summary>Os cinco modelos da rodada 2 C (verde e vermelho, placa e processador unidos, placar esportivo, cartão glass, radar): medem, não quebram com dados vazios ou extremos e obedecem às duas chaves.</summary>
[Collection("Headless")]
public class OverlayR2CTests
{
    public static IEnumerable<object[]> Ids => new[] { "verdevermelho", "placaprocunidos", "placaresportivo", "cartaoglass", "radar" }.Select(i => new object[] { i });

    private static OverlayData Vazio => new("GPU", "CPU", null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

    private static OverlayData Extremo => new("AMD RADEON RX 7900 XTX 24 GB OVERCLOCKED EDITION", "INTEL CORE ULTRA 9 285K EXTREME EDITION", 1000, 1000.0,
        new FpsSummary(1000, 1000, 1000, 1000, 1000, TimeSpan.FromSeconds(42)), TimeSpan.FromMinutes(125),
        100, 100, 1000, 3000, 0, null, 100, 100, 5.9, 128.5, 24.0, 100,
        new GameInfo("jogo", "Um jogo com um nome absurdamente longo para testar o corte do texto", 3840, 2160, 240),
        null, [.. Enumerable.Range(0, 300).Select(i => i % 7 == 0 ? 0.0 : i % 11 == 0 ? double.NaN : 1 + i % 5)], [100, 100], 100, 24.0);

    private static (OverlayViewModel Vm, Control View) Montar(string id, OverlayData data, bool nome = true, bool logo = true)
    {
        var vm = new OverlayViewModel();
        vm.Apply(data, new OverlaySettings { ShowGameName = nome, ShowLogo = logo });
        var view = OverlayCatalog.Get(id).Create();
        view.DataContext = vm;
        return (vm, view);
    }

    private static bool Visivel(Control view, string nome) =>
        view.FindControl<Control>(nome)!.IsVisible;

    [Theory]
    [MemberData(nameof(Ids))]
    public Task Mede_ComDadosDeExemplo_VazioEExtremo(string id) => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var data in new[] { OverlayDataBuilder.Sample, Vazio, Extremo })
        {
            var (_, view) = Montar(id, data);
            var janela = new Window { Content = view, Width = 900, Height = 900 };
            janela.Show();
            Dispatcher.UIThread.RunJobs();
            view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.True(view.DesiredSize.Width > 100 && view.DesiredSize.Height > 100, $"{id}: {view.DesiredSize}");
            Assert.True(view.DesiredSize.Width < 700, $"{id} largo demais: {view.DesiredSize}");
            janela.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Theory]
    [MemberData(nameof(Ids))]
    public Task ChavesDoNomeEDoLogo_MostramEEscondem(string id) => TileTests.Sessao.Dispatch(() =>
    {
        var (_, ligado) = Montar(id, OverlayDataBuilder.Sample);
        Assert.True(Visivel(ligado, "GameName"));
        Assert.True(Visivel(ligado, "Logo"));
        var (_, desligado) = Montar(id, OverlayDataBuilder.Sample, nome: false, logo: false);
        Assert.False(Visivel(desligado, "GameName"));
        Assert.False(Visivel(desligado, "Logo"));
        // Sem nome de jogo, a etiqueta do nome também some, mesmo com a chave ligada.
        var (_, semJogo) = Montar(id, OverlayDataBuilder.Sample with { Game = null });
        Assert.False(Visivel(semJogo, "GameName"));
        Assert.True(Visivel(semJogo, "Logo"));
    }, TestContext.Current.CancellationToken);

    [Theory]
    [MemberData(nameof(Ids))]
    public Task Desenha_ESalvaOsPngs(string id) => TileTests.Sessao.Dispatch(() =>
    {
        foreach (var (rotulo, data, nome, logo) in new[]
        {
            ("exemplo", OverlayDataBuilder.Sample with { Recording = TimeSpan.FromSeconds(42) }, true, true),
            ("vazio", Vazio, true, true),
            ("extremo", Extremo, true, true),
            ("sem-chaves", OverlayDataBuilder.Sample, false, false),
        })
        {
            var (vm, view) = Montar(id, data, nome, logo);
            vm.GraphicsNote = rotulo == "exemplo" ? "Ultra · DLSS Qualidade · RT desligado" : rotulo == "extremo" ? "Ultra Extremo · DLSS Qualidade · RT Path Tracing ligado · Frame Generation" : "";
            var fundo = new Grid
            {
                Background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                    GradientStops = [new GradientStop(Color.Parse("#3C9A4A"), 0), new GradientStop(Color.Parse("#E8A33C"), 0.5), new GradientStop(Color.Parse("#3868D8"), 1)],
                },
                Width = 640, Height = 760,
                Children = { view },
            };
            view.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
            view.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
            var janela = new Window { Content = fundo, Width = 640, Height = 760 };
            janela.Show();
            Dispatcher.UIThread.RunJobs();
            var (bmp, pintados) = MachineArtTests.Renderizar(fundo, 640, 760);
            janela.Close();
            Assert.True(pintados > 0);
            MachineArtTests.Salvar(bmp, $"overlay-r2-c/{id}-{rotulo}");
            bmp.Dispose();
        }
    }, TestContext.Current.CancellationToken);

    [Theory]
    [MemberData(nameof(Ids))]
    public Task ConfiguracaoGrafica_VaziaEscondeALinha_ComTextoMostra(string id) => TileTests.Sessao.Dispatch(() =>
    {
        var (vm, view) = Montar(id, OverlayDataBuilder.Sample);
        var janela = new Window { Content = view, Width = 900, Height = 900 };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var semNota = view.DesiredSize.Height;
        Assert.False(Visivel(view, "GraphicsNote"));
        vm.GraphicsNote = "Ultra · DLSS Qualidade · RT desligado";
        Dispatcher.UIThread.RunJobs();
        view.InvalidateMeasure();
        view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Assert.True(Visivel(view, "GraphicsNote"));
        Assert.True(view.DesiredSize.Height >= semNota);
        vm.GraphicsNote = "";
        Dispatcher.UIThread.RunJobs();
        Assert.False(Visivel(view, "GraphicsNote"));
        janela.Close();
    }, TestContext.Current.CancellationToken);
}
