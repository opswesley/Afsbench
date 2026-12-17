using AfsBench.App.Overlay;
using AfsBench.App.Overlay.Styles;
using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;

namespace AfsBench.App.Tests;

/// <summary>Lote A do overlay (Mesa, Terminal verde, Placa e processador, Linhas com tendência): medem, não quebram e respeitam as duas opções.</summary>
[Collection("Headless")]
public class OverlayLoteATests
{
    public static TheoryData<string> Ids => new() { "mesa", "terminal", "placacpu", "tendencias" };

    private static readonly OverlayData Vazio = new("GPU", "CPU", null, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null);

    private static readonly OverlayData Extremo = OverlayDataBuilder.Sample with
    {
        GpuName = "AMD Radeon RX 7900 XTX Gaming OC Edition", CpuName = "Ryzen 9 7950X3D 16-Core Processor Edition",
        Fps = 1000, FrameTimeMs = 1.0, GpuTemp = 100, GpuLoad = 100, GpuPower = 999, GpuClock = 3999, CpuTemp = 100,
        CpuLoad = 100, CpuClockGhz = 5.7, RamUsedGb = 123.4, VramUsedGb = 12.5, VramTotalGb = 24, RamLoad = 100,
        FanRpm = null, FanPercent = null, Game = new GameInfo("x", "Um jogo com um nome absurdamente comprido para testar", 3840, 2160, 240),
    };

    // O UserControl precisa do modelo visual do tema Fluent para medir, como no programa.
    private static void ComTema(Action corpo)
    {
        var app = Application.Current!;
        var fluent = new FluentTheme();
        app.Styles.Add(fluent);
        try { corpo(); }
        finally { app.Styles.Remove(fluent); }
    }

    private static OverlayViewModel Modelo(OverlayData dados, bool nome = true, bool logo = true, FanMode fans = FanMode.Desligado, string id = "vidro")
    {
        var vm = new OverlayViewModel();
        // Aplica duas vezes para o histórico ter mais de um ponto.
        var s = new OverlaySettings { Style = id, ShowGameName = nome, ShowLogo = logo, Fans = fans }.Normalize();
        vm.Apply(dados, s);
        vm.Apply(dados with { Fps = dados.Fps is { } f ? f * 0.9 : null }, s);
        return vm;
    }

    private static Control Criar(string id, OverlayViewModel vm)
    {
        var view = OverlayCatalog.Get(id).Create();
        view.DataContext = vm;
        return view;
    }

    // Mostra a tela numa janela (o modelo visual só vale com ela na árvore) e devolve a janela já medida.
    private static Window Abrir(Control view)
    {
        var janela = new Window
        {
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = Avalonia.Media.Brushes.Black,
            Content = new Border { Padding = new Thickness(12), Child = view },
        };
        janela.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return janela;
    }

    private static void Conferir(string id, string nome, OverlayData dados)
    {
        var view = Criar(id, Modelo(dados, id: id));
        var janela = Abrir(view);
        try
        {
            Assert.True(view.Bounds.Width > 150 && view.Bounds.Height > 100, $"{id}/{nome}: {view.Bounds}");
            var w = (int)Math.Ceiling(janela.Bounds.Width);
            var h = (int)Math.Ceiling(janela.Bounds.Height);
            var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
            Assert.True(pintados > w * h / 2, $"{id}/{nome}: só {pintados} pixels");
            MachineArtTests.Salvar(bmp, $"overlay-lote-a/{id}-{nome}");
            bmp.Dispose();
        }
        finally { janela.Close(); }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public Task Mede_ComDadosDeExemplo_VaziosEExtremos(string id) => TileTests.Sessao.Dispatch(() => ComTema(() =>
    {
        Conferir(id, "exemplo", OverlayDataBuilder.Sample);
        Conferir(id, "vazio", Vazio);
        Conferir(id, "extremo", Extremo);
    }), TestContext.Current.CancellationToken);

    [Theory]
    [MemberData(nameof(Ids))]
    public Task OpcoesDeNomeELogo_MostramEEscondem(string id) => TileTests.Sessao.Dispatch(() => ComTema(() =>
    {
        void Ver(bool nome, bool logo)
        {
            var view = Criar(id, Modelo(OverlayDataBuilder.Sample, nome, logo, id: id));
            var janela = Abrir(view);
            var n = ((UserControl)view).FindControl<Control>("GameName");
            var l = ((UserControl)view).FindControl<Control>("Logo");
            Assert.NotNull(n);
            Assert.NotNull(l);
            Assert.Equal(nome, n!.IsVisible);
            Assert.Equal(logo, l!.IsVisible);
            Assert.True(view.Bounds.Height > 100);
            janela.Close();
        }
        Ver(true, true);
        Ver(false, true);
        Ver(true, false);
        Ver(false, false);
        // Sem nome de jogo no dado, o nome some mesmo com a opção ligada.
        var semJogo = Criar(id, Modelo(OverlayDataBuilder.Sample with { Game = null }, id: id));
        var j2 = Abrir(semJogo);
        Assert.False(((UserControl)semJogo).FindControl<Control>("GameName")!.IsVisible);
        j2.Close();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public void TendenciasLinha_PontosFicamDentroEIgnoramValoresInvalidos()
    {
        var pts = TendenciasLinha.Pontos([10, 20, double.NaN, 30], 5, new Size(100, 50));
        Assert.Equal(3, pts.Count);
        Assert.All(pts, p => Assert.InRange(p.Y, 0, 50));
        Assert.Equal(0, pts[0].X);
        Assert.Equal(100, pts[^1].X);
        Assert.Empty(TendenciasLinha.Pontos([], 5, new Size(100, 50)));
        // Linha reta: não vira montanha (fica no meio).
        var reta = TendenciasLinha.Pontos([50, 50, 50], 10, new Size(100, 50));
        Assert.All(reta, p => Assert.Equal(25, p.Y, 3));
    }

    [Fact]
    public void MesaNumeros_LeVirgulaETotalDaVram()
    {
        Assert.Equal(5.1, MesaNumeros.Ler("5,1"));
        Assert.Null(MesaNumeros.Ler("-"));
        Assert.Equal(8, MesaNumeros.Total(" / 8 GB"));
        Assert.Null(MesaNumeros.Total(" GB"));
        Assert.Equal(1, MesaNumeros.Fracao("9999", 100));
        Assert.Equal(0, MesaNumeros.Ventoinha("PARADA"));
        Assert.Equal(0.5, MesaNumeros.Ventoinha("50%"));
    }
}
