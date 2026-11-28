using System.Runtime.CompilerServices;
using AfsBench.App.Controls;
using AfsBench.App.Controls.Art;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

/// <summary>
/// Benchmarks dentro do programa (ShellView), com o histórico do PC do Lucas: as 4 peças em 1920, com o aviso de
/// administrador aberto e em 1366, e com a Estabilidade do processador rodando há 34 minutos (cargas falsas: nada
/// esquenta de verdade).
/// </summary>
[Collection("Headless")]
public sealed class BenchmarksViewTests
{
    private const double AlturaComAviso = 792;

    private static (ShellView Janela, BenchmarksView View, ContentControl Pagina) Shell(BenchmarksViewModel vm, int w, int h, TempPaths temp, bool admin)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        // A aba Resultados existe no programa: com ela as abas em pílula aparecem.
        var resultados = (CompareViewModel)RuntimeHelpers.GetUninitializedObject(typeof(CompareViewModel));
        var shell = new ShellViewModel(() => admin, hw, new SensorsViewModel(a => a()), benchmarks: vm, compare: resultados);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Benchmarks");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Benchmarks");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<BenchmarksViewModel>((_, _) => new BenchmarksView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var view = janela.GetVisualDescendants().OfType<BenchmarksView>().Single();
        var pagina = janela.GetVisualDescendants().OfType<ContentControl>().First(c => c.Content is BenchmarksViewModel);
        return (janela, view, pagina);
    }

    private static double Baixo(Visual c, Visual janela) => c.TranslatePoint(new Point(0, c.Bounds.Height), janela)!.Value.Y;

    /// <summary>Texto mais largo ou mais alto que o espaço dele, sem reticências (as reticências são permitidas).</summary>
    private static bool Estourado(TextBlock t)
    {
        if (!t.IsEffectivelyVisible || string.IsNullOrEmpty(t.Text) || t.TextTrimming != TextTrimming.None)
            return false;
        var layout = t.TextLayout;
        var largura = t.TextWrapping == TextWrapping.NoWrap ? layout.WidthIncludingTrailingWhitespace : layout.Width;
        return largura > t.Bounds.Width + 0.5 || layout.Height > t.Bounds.Height + 0.5;
    }

    private static bool ComReticencias(TextBlock t) =>
        t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text) && t.TextLayout.TextLines.Any(l => l.HasCollapsed);

    private static void Tela(BenchmarksViewModel vm, string nome, int w, int h, bool cabe, TempPaths temp, bool admin = true,
        Action<BenchmarksView, ShellView>? conferir = null)
    {
        var (janela, view, pagina) = Shell(vm, w, h, temp, admin);
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        Assert.True(view.Listening);

        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        Assert.Equal(cabe, view.FitsHeight);
        Assert.Equal(w >= 1900 ? 600 : 440, view.HeroWidth);
        var baixo = Baixo(pagina, janela);
        var cartao = view.FindControl<Border>("PartCard")!;
        var heroi = view.FindControl<Panel>("Hero")!;
        var historico = view.FindControl<Border>("HistoryCard")!;
        if (cabe)
        {
            // Em 1920 a página enche a altura útil e não rola; os dois cartões terminam no fim (sem faixa vazia).
            Assert.Equal(admin ? GpuViewTests.AlturaUtil1920 : AlturaComAviso, pagina.Bounds.Height, 1);
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            foreach (var c in new Visual[] { cartao, heroi })
                Assert.True(Baixo(c, janela) >= baixo - 8 - 1 && Baixo(c, janela) <= baixo + 0.5, $"{nome}: {c.GetType().Name} termina em {Baixo(c, janela)}, a página em {baixo}");
            // O histórico fica com a sobra do cartão, até o fim dele.
            var dentro = cartao.TranslatePoint(new Point(0, cartao.Bounds.Height - cartao.Padding.Bottom), janela)!.Value.Y;
            Assert.True(Math.Abs(Baixo(historico, janela) - dentro) <= 1, $"{nome}: o histórico termina em {Baixo(historico, janela)}, o cartão em {dentro}");
            Assert.True(historico.Bounds.Height >= 120 - 0.5, $"{nome}: histórico com {historico.Bounds.Height}");
            // Herói: a ficha encosta no desenho, e a sobra embaixo da ficha é pequena.
            var arte = view.FindControl<Panel>("HeroArt")!;
            var ficha = view.FindControl<ItemsControl>("Spec")!;
            var vaoFicha = ficha.TranslatePoint(new Point(0, 0), janela)!.Value.Y - Baixo(arte, janela);
            Assert.True(vaoFicha <= 12.5, $"{nome}: {vaoFicha:0} entre o desenho e a ficha");
            var vaoMiniaturas = view.FindControl<UniformGrid>("Thumbs")!.TranslatePoint(new Point(0, 0), janela)!.Value.Y - Baixo(ficha, janela);
            Assert.True(vaoMiniaturas <= 110, $"{nome}: {vaoMiniaturas:0} vazios embaixo da ficha");
            // Histórico sem vazio grande: o gráfico fica com a sobra; sem lugar para ele, a lista enche o cartão.
            var grade = view.FindControl<Grid>("HistoryGrid")!;
            var ultimo = view.ShowsChart ? view.FindControl<Border>("ChartBox")! : (Visual)view.FindControl<ScrollViewer>("HistoryScroll")!;
            var sobra = Baixo(grade, janela) - Baixo(ultimo, janela);
            // (sem gráfico, a sobra foi para as linhas dos testes, que crescem até o máximo do modelo)
            Assert.True(sobra <= (view.ShowsChart ? 1 : 16), $"{nome}: {sobra:0} vazios no histórico (linhas +{view.RowExtra:0})");
            if (view.ShowsChart)
                Assert.True(view.FindControl<Border>("ChartBox")!.Bounds.Height >= BenchmarksView.ChartMin - 0.5,
                    $"{nome}: gráfico com {view.FindControl<Border>("ChartBox")!.Bounds.Height:0}, linhas +{view.RowExtra:0}");
            // O botão principal da peça e o Rodar todos (ou o Parar) ficam na tela.
            foreach (var nomeBotao in new[] { "RunPart", vm.IsRunning ? "StopButton" : "RunAll" })
            {
                var b = view.FindControl<Button>(nomeBotao)!;
                Assert.True(b.IsEffectivelyVisible && Baixo(b, janela) <= baixo, $"{nome}: {nomeBotao} fora da tela");
            }
        }
        else
        {
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{nome}: a página deveria rolar");
        }

        // Cada linha de teste tem a altura que precisa (nada cortado) e o botão inteiro dentro dela.
        var linhas = view.FindControl<ItemsControl>("RowList")!.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("row")).ToList();
        Assert.Equal(vm.SelectedPart.Rows.Count, linhas.Count);
        foreach (var l in linhas)
        {
            Assert.True(l.Bounds.Height >= l.DesiredSize.Height - 0.5, $"{nome}: linha cortada ({l.Bounds.Height} de {l.DesiredSize.Height})");
            var botao = l.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible);
            Assert.True(Baixo(botao, janela) <= Baixo(l, janela) + 0.5);
            Assert.True(botao.Bounds.Width >= 140, $"{nome}: botão estreito ({botao.Bounds.Width})");
        }
        // Nenhum texto passa do espaço dele; reticências só fora dos números e nomes.
        var textos = view.GetVisualDescendants().OfType<TextBlock>().ToList();
        var estourados = textos.Where(Estourado).Select(t => $"\"{t.Text}\"").ToList();
        Assert.True(estourados.Count == 0, $"{nome}: textos estourados: {string.Join(", ", estourados)}");
        var importantes = textos.Where(t => t.Classes.Contains("score") || t.Classes.Contains("nm") || t.Name is "Badge" or "RunningName"
                                            || t.Text == vm.SelectedPart.RunPartText).ToList();
        Assert.DoesNotContain(importantes, ComReticencias);
        Assert.All(textos.Where(t => t.IsEffectivelyVisible), t => Assert.DoesNotContain("—", t.Text ?? ""));

        conferir?.Invoke(view, janela);

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        var girando = view.GetVisualDescendants().OfType<GpuArt>().Single(g => g.Name == "HeroGpu");
        var marcos = view.GetVisualDescendants().OfType<MilestoneBar>().ToList();
        janela.Close();
        Dispatcher.UIThread.RunJobs();

        // Saiu da tela: ela não escuta mais o ViewModel, e a ventoinha para.
        Assert.False(view.Listening);
        Assert.False(girando.Girando);
        Assert.All(marcos, m => Assert.False(m.IsAttachedToVisualTree()));
    }

    internal static BenchmarksViewModel NovoVm(TempPaths temp, StabilityRunner? estabilidade = null)
    {
        var store = new BenchmarkStore(temp.Paths);
        if (store.LoadAll().Count == 0)
            BenchSamples.Seed(store);
        return new BenchmarksViewModel(new BenchmarkRunner(new FakeTimeProvider()), store,
            (_, _, _) => new FakeBenchEngine(() => 100), () => new GuardLimits(87, 83), () => (null, null), () => false, () => false,
            a => a(), BenchSamples.Drives)
        {
            Stability = estabilidade,
            Inventory = BenchSamples.Inventory,
            Layout = () => MemoryViewModelTests.Layout4 with { Gpu = new AfsBench.Core.Hardware.PcieLink("RTX 5060", 8, 8) },
            DriveCards = BenchSamples.Cards,
        };
    }

    private static void Processador(BenchmarksView view, ShellView _)
    {
        var textos = view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
        Assert.Contains("2.558", textos);
        Assert.Contains("+4% desde a última", textos);
        Assert.Contains("42 min sem problema", textos);
        Assert.Contains("Rodar só os 3 testes de nota desta peça", textos);
        Assert.Contains("8 núcleos, 16 threads", textos);
        var change = view.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "+4% desde a última");
        Assert.Equal(((ISolidColorBrush)Application.Current!.FindResource("Afs.Ok")!).Color, ((ISolidColorBrush)change.Foreground!).Color);
        // O histórico em linha com as 4 vezes e o histórico embaixo com as anotações.
        Assert.Contains(view.GetVisualDescendants().OfType<HistorySpark>(), s => s.Values?.Count == 4 && s.IsEffectivelyVisible);
        Assert.Equal(4, view.FindControl<ItemsControl>("HistoryList")!.GetVisualDescendants().OfType<TextBox>().Count());
        Assert.False(view.FindControl<StackPanel>("DiskPick")!.IsEffectivelyVisible);
    }

    [Fact]
    public Task Benchmarks_DentroDoPrograma_NasLargurasENasPecas() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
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
            var vm = NovoVm(temp);
            Tela(vm, "benchmarks-1920", 1920, 1040, cabe: true, temp, conferir: Processador);
            Tela(vm, "benchmarks-1920-aviso", 1920, 1040, cabe: true, temp, admin: false, conferir: Processador);
            Tela(vm, "benchmarks-1366", 1366, 768, cabe: false, temp, conferir: Processador);

            vm.SelectPartCommand.Execute(vm.Parts[1]);
            Tela(vm, "benchmarks-memoria-1920", 1920, 1040, cabe: true, temp, conferir: (view, _) =>
            {
                var textos = view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
                Assert.Contains("41,2", textos);
                Assert.Contains("78,9", textos);
                Assert.Contains("Aguentou", textos);
                Assert.Contains("Rodar (12 min)", textos);
                // Latência caiu: "-13%" em verde.
                var lat = view.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "-13% desde a última");
                Assert.Equal(((ISolidColorBrush)Application.Current!.FindResource("Afs.Ok")!).Color, ((ISolidColorBrush)lat.Foreground!).Color);
                // Poucas vezes no histórico: o gráfico da evolução fica com a sobra.
                Assert.True(view.ShowsChart);
                Assert.Equal(2, view.FindControl<HistorySpark>("Chart")!.Values!.Count);
            });
            vm.SelectPartCommand.Execute(vm.Parts[2]);
            Tela(vm, "benchmarks-placa-1920", 1920, 1040, cabe: true, temp, conferir: (view, _) =>
                Assert.True(view.GetVisualDescendants().OfType<GpuArt>().Single(g => g.Name == "HeroGpu").Girando));
            vm.SelectPartCommand.Execute(vm.Parts[3]);
            void Disco(BenchmarksView view, ShellView _)
            {
                Assert.True(view.FindControl<StackPanel>("DiskPick")!.IsEffectivelyVisible);
                var unidades = view.FindControl<ListBox>("DrivePick")!;
                Assert.Equal(3, unidades.ItemCount);
                Assert.Same(vm.SelectedDrive, unidades.SelectedItem);
                Assert.Equal("1 GB", ((DiskSizeChoice)view.FindControl<ListBox>("SizePick")!.SelectedItem!).Label);
                // A pílula escolhida tem o texto na cor do fundo (aparece sobre o branco).
                var escolhida = unidades.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.IsSelected).GetVisualDescendants().OfType<TextBlock>().First();
                Assert.Equal("C:", escolhida.Text);
                Assert.Equal(((ISolidColorBrush)Application.Current!.FindResource("Afs.Bg")!).Color, ((ISolidColorBrush)escolhida.Foreground!).Color);
            }
            Tela(vm, "benchmarks-disco-1920", 1920, 1040, cabe: true, temp, conferir: Disco);
            Tela(vm, "benchmarks-disco-1366", 1366, 768, cabe: false, temp, conferir: Disco);
            vm.SelectPartCommand.Execute(vm.Parts[0]);

            // Estabilidade do processador rodando há 34 minutos: o marco de 30 aceso, o Parar na linha e em cima.
            var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero));
            var runner = new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), time);
            var rodando = NovoVm(temp, new StabilityRunner(runner));
            var linha = rodando.StabilityRows[0];
            var run = rodando.RunCommand.ExecuteAsync(linha);
            var inicio = new DateTimeOffset(2026, 11, 13, 20, 0, 0, TimeSpan.Zero);
            for (var i = 0; i <= 34; i++)
            {
                runner.Feed(TestsViewModelTests.Leitura(inicio.AddMinutes(i), 74 + i % 4, 40));
                Assert.True(SpinWait.SpinUntil(() => runner.Pending == 0, 2000));
                time.Advance(TimeSpan.FromSeconds(1));
            }
            Assert.True(SpinWait.SpinUntil(() => { Dispatcher.UIThread.RunJobs(); return linha.Minutes >= 34; }, 3000));
            Tela(rodando, "benchmarks-estabilidade-1920", 1920, 1040, cabe: true, temp, conferir: (view, _) =>
            {
                Assert.True(view.FindControl<Grid>("RunInfo")!.IsEffectivelyVisible);
                Assert.True(view.FindControl<Button>("StopButton")!.IsEffectivelyVisible);
                Assert.Equal("Processador: estabilidade", view.FindControl<TextBlock>("RunningName")!.Text);
                var textos = view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text).ToList();
                Assert.Contains("34 min sem problema", textos);
                Assert.Contains("Parar", textos);
                Assert.Equal(2, MilestoneBar.Reached(view.GetVisualDescendants().OfType<MilestoneBar>().Single(m => m.IsEffectivelyVisible).Minutes));
                // Os outros Rodar ficam apagados.
                var botoes = view.FindControl<ItemsControl>("RowList")!.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
                Assert.Single(botoes, b => b.IsEffectivelyEnabled);
                Assert.False(view.FindControl<Button>("RunPart")!.IsEffectivelyEnabled);
            });
            rodando.StopCommand.Execute(null);
            Assert.True(SpinWait.SpinUntil(() => { Dispatcher.UIThread.RunJobs(); return run.IsCompleted; }, 5000), "a estabilidade não parou");
            Assert.False(runner.IsRunning);
        }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);
}
