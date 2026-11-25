using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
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
/// Testes > Memória RAM dentro do programa (ShellView), com o teste completo rodando no PC do Lucas: passada 1 de 3,
/// padrão 3 com 40%, nenhum erro. O teste é falso: nada é gravado na memória de verdade.
/// </summary>
[Collection("Headless")]
public sealed class MemoryViewTests
{
    private const double AlturaComAviso = 792;

    private static readonly string[] Quadros =
        ["Erros encontrados", "Conferido neste padrão", "Falta", "Passada", "Padrão", "Velocidade da conferência"];

    private static (MemoryViewModel Vm, TaskCompletionSource<MemoryCheckResult> Fim, Task Rodando) TesteRodando()
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var fim = new TaskCompletionSource<MemoryCheckResult>();
        var vm = new MemoryViewModel(MemoryViewModelTests.Inv, _ => Task.FromResult(new MemorySpeedResult(78.4, 41.2, 30.5, 35.1)),
            (_, p, ct) =>
            {
                aviso = p;
                ct.Register(() => fim.TrySetResult(new MemoryCheckResult(20_000_000_000L, 0, 3, 0, [], true, TimeSpan.FromMinutes(6))));
                return fim.Task;
            }, a => a())
        {
            Layout = () => MemoryViewModelTests.Layout4,
            AvailableBytes = () => MemoryViewModelTests.Livre,
            LoadLast = () => new MemoryCheckRecord(new DateTimeOffset(2026, 11, 15, 21, 30, 0, TimeSpan.FromHours(-3)), 2, 0, 18L << 30, TimeSpan.FromMinutes(41)),
            Time = Brasilia(),
        };
        vm.RefreshSummary();
        var rodando = vm.StartCheckCommand.ExecuteAsync(null);
        Assert.True(vm.IsChecking);
        aviso!.Report(MemoryViewModelTests.Andamento(1, 3, 3, 0.4, 0, TimeSpan.FromSeconds(343)));
        return (vm, fim, rodando);
    }

    private static FakeTimeProvider Brasilia()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 22, 23, 0, 0, TimeSpan.Zero));
        time.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT"));
        return time;
    }

    private static (ShellView Janela, MemoryView View, ContentControl Pagina) Shell(MemoryViewModel vm, int w, int h, TempPaths temp, bool admin = true)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        // A aba Ao vivo existe no programa: com ela as abas em pílula aparecem.
        var aoVivo = new TestsViewModel(new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), new FakeTimeProvider()),
            new SettingsStore(temp.Paths), () => null, a => a());
        var shell = new ShellViewModel(() => admin, hw, new SensorsViewModel(a => a()), tests: aoVivo, memory: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Testes");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Memória RAM");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<MemoryViewModel>((_, _) => new MemoryView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var view = janela.GetVisualDescendants().OfType<MemoryView>().Single();
        var pagina = janela.GetVisualDescendants().OfType<ContentControl>().First(c => c.Content is MemoryViewModel);
        return (janela, view, pagina);
    }

    private static double Baixo(Visual c, Visual janela) => c.TranslatePoint(new Point(0, c.Bounds.Height), janela)!.Value.Y;

    // Fim do conteúdo de um cartão (sem o padding de baixo).
    private static double Dentro(Border b, Visual janela) => b.TranslatePoint(new Point(0, b.Bounds.Height - b.Padding.Bottom), janela)!.Value.Y;

    private static void Tela(MemoryViewModel vm, string nome, int w, int h, bool cabe, TempPaths temp, bool admin = true)
    {
        var (janela, view, pagina) = Shell(vm, w, h, temp, admin);
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        Assert.True(view.Listening);

        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var root = view.FindControl<Grid>("Root")!;
        Assert.Equal(cabe, view.FitsHeight);
        Assert.True(root.Bounds.Height >= scroll.Viewport.Height - 8 - 1, $"{nome}: a página tem {root.Bounds.Height} de {scroll.Viewport.Height}");

        // O topo do teste rodando: o que está conferindo, os erros e o Parar.
        var parar = view.FindControl<Button>("StopButton")!;
        Assert.True(parar.IsEffectivelyVisible && parar.IsEffectivelyEnabled);
        Assert.False(view.FindControl<Grid>("IdleTop")!.IsVisible);
        Assert.Equal("passada 1 de 3, padrão 3 de 5: Bits andando", view.FindControl<TextBlock>("Status")!.Text);
        Assert.Equal("0", view.FindControl<TextBlock>("ErrCount")!.Text);

        // Os 6 quadros, na ordem do modelo, com número.
        var tiles = view.GetVisualDescendants().OfType<Tile>().ToList();
        Assert.Equal(Quadros, tiles.Select(t => t.Title));
        Assert.All(tiles, t => Assert.NotNull(t.Value));
        Assert.Equal(("0", "7,5", "31", "1", "3", "0,13"), (tiles[0].Value, tiles[1].Value, tiles[2].Value, tiles[3].Value, tiles[4].Value, tiles[5].Value));
        Assert.Equal(["GB", "min", "de 3", "de 5", "GB/s"], tiles.Skip(1).Select(t => t.Unit));
        // Os tracinhos: 3 passadas e 5 padrões.
        Assert.Equal(3, view.FindControl<ItemsControl>("PassSteps")!.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("step")));
        var padroes = view.FindControl<ItemsControl>("PatternSteps")!.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("step")).ToList();
        Assert.Equal(5, padroes.Count);
        Assert.Equal([true, true, false, false, false], padroes.Select(b => b.Classes.Contains("done")));
        Assert.Contains("now", padroes[2].Classes);

        // Os pentes: A1 vazio tracejado, B1, C1 e D1 com o "rodando a 2400" em laranja.
        var slots = view.FindControl<ItemsControl>("SlotList")!;
        var tracejados = slots.GetVisualDescendants().OfType<Rectangle>().Where(r => r.Classes.Contains("dash")).ToList();
        Assert.Single(tracejados, r => r.IsEffectivelyVisible);
        Assert.NotNull(tracejados.Single(r => r.IsEffectivelyVisible).StrokeDashArray);
        var lentos = slots.GetVisualDescendants().OfType<TextBlock>().SelectMany(t => t.Inlines ?? []).OfType<Run>()
            .Where(r => r.Text == "rodando a 2400").ToList();
        Assert.Equal(3, lentos.Count);
        var laranja = (ISolidColorBrush)Application.Current!.FindResource("Afs.Warn")!;
        Assert.All(lentos, r => Assert.Equal(laranja.Color, ((ISolidColorBrush)r.Foreground!).Color));
        Assert.Equal("18,6 GB", view.FindControl<TextBlock>("Free")!.Text);
        Assert.Contains("ok", view.FindControl<Border>("Last")!.Classes);

        var baixo = Baixo(pagina, janela);
        var pentes = view.FindControl<Border>("Sticks")!;
        if (cabe)
        {
            // Em 1920 a página enche a altura útil (menos com o aviso aberto), não rola, e o Parar e os quadros ficam
            // inteiros na tela.
            Assert.Equal(admin ? GpuViewTests.AlturaUtil1920 : AlturaComAviso, pagina.Bounds.Height, 1);
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            Assert.True(Baixo(parar, janela) <= baixo, $"{nome}: o Parar sai da página");
            foreach (var t in tiles)
                Assert.True(Baixo(t, janela) <= baixo + 0.5, $"{nome}: o quadro {t.Title} termina em {Baixo(t, janela)}, a página em {baixo}");
            // Sem faixa vazia: os quadros de baixo e o cartão dos pentes terminam no fim da página (só a margem de 8).
            Assert.True(tiles.Max(t => Baixo(t, janela)) >= baixo - 8 - 1, $"{nome}: sobra espaço embaixo dos quadros");
            Assert.True(Baixo(pentes, janela) >= baixo - 8 - 1, $"{nome}: sobra espaço embaixo dos pentes");
        }
        else
        {
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{nome}: a página deveria rolar");
        }

        // Nada cortado: o rodapé de cada quadro termina dentro dele, e o fim do cartão dos pentes (a frase) cabe nele.
        foreach (var t in tiles)
        {
            var rodape = t.GetVisualDescendants().OfType<ContentPresenter>().Single(c => ReferenceEquals(c.Content, t.Footer));
            var dentro = t.TranslatePoint(new Point(0, t.Bounds.Height - t.Padding.Bottom), janela)!.Value.Y;
            Assert.True(rodape.Bounds.Height >= rodape.DesiredSize.Height - 0.5 && Baixo(rodape, janela) <= dentro + 0.5,
                $"{nome}: o quadro {t.Title} corta o rodapé ({Baixo(rodape, janela)} de {dentro})");
        }
        var grade = (Grid)pentes.Child!;
        foreach (var filho in grade.Children)
            Assert.True(filho.Bounds.Height >= filho.DesiredSize.Height - 0.5 && Baixo(filho, janela) <= Dentro(pentes, janela) + 0.5,
                $"{nome}: {filho.GetType().Name} corta no cartão dos pentes ({Baixo(filho, janela)} de {Dentro(pentes, janela)})");
        Assert.True(Baixo(parar, janela) <= Math.Min(baixo, h), $"{nome}: o Parar sai da tela");

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();

        // Saiu da tela: ela não escuta mais o ViewModel.
        Assert.False(view.Listening);
    }

    [Fact]
    public Task MemoriaRam_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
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
            var (vm, _, rodando) = TesteRodando();
            Tela(vm, "memoria-1920", 1920, 1040, cabe: true, temp);
            Tela(vm, "memoria-1920-aviso", 1920, 1040, cabe: true, temp, admin: false);
            Tela(vm, "memoria-1366", 1366, 768, cabe: false, temp);

            // Parar: o topo volta para as passadas e o Iniciar, com o resultado.
            vm.StopCheckCommand.Execute(null);
            Assert.True(SpinWait.SpinUntil(() => { Dispatcher.UIThread.RunJobs(); return rodando.IsCompleted; }, 5000), "o teste não parou");
            var (janela, view, _) = Shell(vm, 1920, 1040, temp);
            var (parado, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
            MachineArtTests.Salvar(parado, "memoria-parado-1920");
            parado.Dispose();
            var iniciar = view.FindControl<Button>("StartButton")!;
            Assert.True(iniciar.IsEffectivelyVisible && iniciar.IsEffectivelyEnabled);
            Assert.False(view.FindControl<Button>("StopButton")!.IsEffectivelyVisible);
            Assert.Equal("Interrompido", view.FindControl<TextBlock>("Verdict")!.Text);
            Assert.Equal("Teste de memória parado pelo usuário.", view.FindControl<TextBlock>("ResultText")!.Text);
            var passadas = view.FindControl<ItemsControl>("Passes")!.GetVisualDescendants().OfType<Button>().ToList();
            Assert.Equal(["1", "3", "5"], passadas.Select(b => b.Content as string ?? b.Content?.ToString()));
            Assert.Contains("on", passadas[1].Classes);
            // A velocidade da RAM não aparece nesta tela.
            Assert.DoesNotContain(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text is { } s && (s.Contains("Latência") || s.Contains("Velocidade da RAM")));
            janela.Close();
            Dispatcher.UIThread.RunJobs();
        }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);
}
