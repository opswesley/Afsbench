using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Games;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

/// <summary>Jogos > Agora: a tela inteira dentro do programa, com Counter-Strike 2 aberto, nas duas larguras.</summary>
[Collection("Headless")]
public sealed class GamesViewTests
{
    private static readonly GameInfo Cs2 = new("cs2.exe", "Counter-Strike 2", 1920, 1080, 75);
    private static readonly FpsSummary Resumo = new(212, 287, 391, 164, 131, TimeSpan.FromMinutes(34));

    private sealed class Frames : IFrameSource
    {
        public event Action<int, double>? Present { add { } remove { } }
        public string? Start() => null;
        public void Dispose() { }
    }

    private sealed class NoWindows : IGameWindowInfo
    {
        public ForegroundApp? Foreground() => null;
        public bool IsAlive(int pid) => false;
        public GameInfo Describe(int pid, string processName) => new(processName, processName, null, null, null);
    }

    private static GamesViewModel Vm(TempPaths temp)
    {
        var store = new GameStore(temp.Paths);
        var settings = new SettingsStore(temp.Paths);
        var tracker = new GameTracker(new Frames(), new NoWindows(), store, settings.Load, () => (null, null), new FakeTimeProvider());
        var vm = new GamesViewModel(tracker, store, settings, a => a());
        vm.Start();
        vm.Tab = "agora";
        vm.Apply(new LiveGameState(Cs2, 287, 3.5, Resumo, null, null)
        {
            Warning = new BottleneckVerdict(Bottleneck.Cpu, "LIMITADO PELA CPU", "UMA THREAD NO MÁXIMO"),
        });
        for (var i = 0; i < 8; i++)
            vm.OnCaptureSaved(new CaptureRecord("c" + i, Cs2, null, "RTX 5060", "Xeon E5-2667 v4", DateTimeOffset.Now.AddHours(-i - 1), DateTimeOffset.Now.AddHours(-i - 1).AddSeconds(60), Resumo));
        var sorte = new Random(3);
        for (var i = 0; i < GamesViewModel.LastMinutePoints; i++)
            vm.FpsSpark.Push(260 + sorte.Next(-40, 90));
        static SensorReading R(string type, SensorKind kind, string name, double? v) => new(name, type, type, type, kind, name, v, "");
        vm.OnSensors(new SensorSnapshot(DateTimeOffset.Now,
        [
            R("CPU", SensorKind.Load, "CPU Core #1", 40), R("CPU", SensorKind.Load, "CPU Core #3", 96),
            R("CPU", SensorKind.Temperature, "CPU Package", 71), R("GPU", SensorKind.Load, "GPU Core", 62),
            R("GPU", SensorKind.Temperature, "GPU Core", 63),
        ]));
        return vm;
    }

    private static (ShellView Janela, GamesView View, ContentControl Pagina) Shell(GamesViewModel vm, int w, int h, TempPaths temp, string aba)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => true, hw, new SensorsViewModel(a => a()), games: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Jogos");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == aba);
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<GamesViewModel>((_, _) => new GamesView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var view = janela.GetVisualDescendants().OfType<GamesView>().Single();
        var pagina = janela.GetVisualDescendants().OfType<ContentControl>().First(c => c.Content is GamesViewModel);
        return (janela, view, pagina);
    }

    private static void Tela(GamesViewModel vm, string nome, int w, int h, bool cabe, TempPaths temp)
    {
        var (janela, view, pagina) = Shell(vm, w, h, temp, "Agora");
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");

        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        Assert.Equal(cabe, view.FitsHeight);
        var baixo = pagina.TranslatePoint(new Point(0, pagina.Bounds.Height), janela)!.Value.Y;
        var gravar = view.FindControl<Button>("RecordButton")!;
        var ajustes = view.FindControl<Border>("Settings")!;
        var recentes = view.FindControl<Border>("Recent")!;
        var tiles = view.GetVisualDescendants().OfType<Tile>().ToList();
        Assert.Equal(7, tiles.Count);
        if (cabe)
        {
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            Assert.True(gravar.TranslatePoint(new Point(0, gravar.Bounds.Height), janela)!.Value.Y <= baixo);
            // Sem faixa vazia: os quadros e as gravações chegam até o fim da página; os ajustes ficam na altura deles
            // (o cartão não é esticado: o conteúdo usa quase tudo) e as gravações aparecem com linhas.
            var conteudo = ((Control)ajustes.Child!).Bounds.Height + ajustes.Padding.Top + ajustes.Padding.Bottom;
            Assert.True(conteudo >= ajustes.Bounds.Height - 2, $"{nome}: ajustes usam {conteudo} de {ajustes.Bounds.Height}");
            Assert.True(recentes.Bounds.Height >= 150 && view.FindControl<ScrollViewer>("RecentScroll")!.IsEffectivelyVisible, $"{nome}: gravações com {recentes.Bounds.Height}");

            foreach (var c in new Control[] { view.FindControl<Grid>("Tiles")!, recentes })
            {
                var y = c.TranslatePoint(new Point(0, c.Bounds.Height), janela)!.Value.Y;
                Assert.True(baixo - y <= 12, $"{nome}: {c.Name} termina em {y}, a página em {baixo}");
            }
        }
        else
            Assert.True(scroll.Extent.Height >= scroll.Viewport.Height - 0.5);

        // Os quadros do FPS e das peças mostram os números do modelo.
        string Valor(Tile t) => t.GetVisualDescendants().OfType<TextBlock>().First(x => x.Name == "PART_Value").Text!;
        Assert.Equal("287", Valor(tiles[0]));
        Assert.Contains("96", tiles.Select(Valor));
        Assert.Contains("62", tiles.Select(Valor));
        Assert.NotEmpty(view.GetVisualDescendants().OfType<SparkLine>());
        Assert.True(view.FindControl<Border>("Bottleneck")!.IsEffectivelyVisible);
        Assert.True(ajustes.Bounds.Width > 300);

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Agora_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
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
            var vm = Vm(temp);
            Tela(vm, "jogos-agora-1920", 1920, 1040, cabe: true, temp);
            Tela(vm, "jogos-agora-985", 1920, 985, cabe: true, temp);
            Tela(vm, "jogos-agora-1366", 1366, 768, cabe: false, temp);

            // Overlay e Histórico seguem funcionando: a mesma tela, sem a faixa do Agora.
            // A aba Overlay desenha as tintas fixas do OverlayViewModel, que outro teste cria fora da thread da tela: aqui só
            // se confere a troca de aba; o Histórico é desenhado de verdade.
            vm.Tab = "overlay";
            Assert.False(vm.IsNowTab);
            Assert.True(vm.IsOverlayTab);
            vm.Tab = "agora";
            foreach (var aba in new[] { "Histórico" })
            {
                var (janela, view, _) = Shell(vm, 1920, 1040, temp, aba);
                MachineArtTests.Renderizar(janela, 1920, 1040).Bmp.Dispose();
                Assert.False(view.FindControl<Grid>("NowRoot")!.IsVisible, aba);
                janela.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);
}
