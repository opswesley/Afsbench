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
/// Testes > Memória RAM dentro do programa (ShellView), no PC do Lucas: com o teste completo rodando (passada 1 de 3,
/// padrão 3 com 40%), parado no meio, com erro e antes de qualquer teste. O teste é falso: nada é gravado na memória
/// de verdade.
/// </summary>
[Collection("Headless")]
public sealed class MemoryViewTests
{
    private const double AlturaComAviso = 792;

    private static readonly string[] Quadros =
        ["Erros encontrados", "Conferido neste padrão", "Falta", "Passada", "Padrão", "Velocidade da conferência"];

    internal static MemoryViewModel NovoVm(Func<int, IProgress<MemoryCheckProgress>, CancellationToken, Task<MemoryCheckResult>> check, bool comUltimo = true) =>
        new(MemoryViewModelTests.Inv, _ => Task.FromResult(new MemorySpeedResult(78.4, 41.2, 30.5, 35.1)), check, a => a())
        {
            Layout = () => MemoryViewModelTests.Layout4,
            AvailableBytes = () => MemoryViewModelTests.Livre,
            LoadLast = () => comUltimo
                ? new MemoryCheckRecord(new DateTimeOffset(2026, 11, 15, 21, 30, 0, TimeSpan.FromHours(-3)), 3, 0, 18L << 30, TimeSpan.FromMinutes(41))
                : null,
            Time = Brasilia(),
        };

    /// <summary>Teste rodando: passada 1 de 3, padrões 1 e 2 feitos, o 3 com 40%. Com "erros", o padrão 2 achou erros.</summary>
    private static (MemoryViewModel Vm, Task Rodando) TesteRodando(long erros = 0, int passadas = 3)
    {
        IProgress<MemoryCheckProgress>? aviso = null;
        var fim = new TaskCompletionSource<MemoryCheckResult>();
        var vm = NovoVm((_, p, ct) =>
        {
            aviso = p;
            ct.Register(() => fim.TrySetResult(new MemoryCheckResult(20_000_000_000L, 0, 3, erros, [], true, TimeSpan.FromMinutes(6))));
            return fim.Task;
        });
        vm.RefreshSummary();
        vm.SelectedPasses = passadas;
        var rodando = vm.StartCheckCommand.ExecuteAsync(null);
        Assert.True(vm.IsChecking);
        aviso!.Report(MemoryViewModelTests.Andamento(1, passadas, 1, 1, 0, TimeSpan.FromSeconds(115)));
        aviso.Report(MemoryViewModelTests.Andamento(1, passadas, 2, 1, erros, TimeSpan.FromSeconds(229)));
        aviso.Report(MemoryViewModelTests.Andamento(1, passadas, 3, 0.4, erros, TimeSpan.FromSeconds(343)));
        return (vm, rodando);
    }

    private static void Parar(MemoryViewModel vm, Task rodando)
    {
        vm.StopCheckCommand.Execute(null);
        Assert.True(SpinWait.SpinUntil(() => { Dispatcher.UIThread.RunJobs(); return rodando.IsCompleted; }, 5000), "o teste não parou");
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

    /// <summary>
    /// Abre a tela, confere a altura e que nada é cortado, roda o que o caso quiser conferir, salva o PNG e fecha.
    /// </summary>
    /// <summary>
    /// Texto cortado: com reticências, mais largo ou mais alto que o espaço dele. Os textos da grade e dos quadros não
    /// podem ficar assim em nenhum dos tamanhos testados.
    /// </summary>
    private static bool Cortado(TextBlock t)
    {
        if (!t.IsEffectivelyVisible || string.IsNullOrEmpty(t.Text))
            return false;
        var layout = t.TextLayout;
        return layout.TextLines.Any(l => l.HasCollapsed)
            || layout.WidthIncludingTrailingWhitespace > t.Bounds.Width - t.Padding.Left - t.Padding.Right + 0.5
            || layout.Height > t.Bounds.Height + 0.5;
    }

    private static void Tela(MemoryViewModel vm, string nome, int w, int h, bool cabe, TempPaths temp, bool admin = true,
        Action<MemoryView, ShellView>? conferir = null, bool rolarAteGrade = false)
    {
        var (janela, view, pagina) = Shell(vm, w, h, temp, admin);
        if (rolarAteGrade)
        {
            var rolagem = view.FindControl<ScrollViewer>("Scroll")!;
            rolagem.Offset = new Vector(0, rolagem.Extent.Height - rolagem.Viewport.Height);
            Dispatcher.UIThread.RunJobs();
        }
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        Assert.True(view.Listening);

        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var root = view.FindControl<Grid>("Root")!;
        Assert.Equal(cabe, view.FitsHeight);
        Assert.True(root.Bounds.Height >= scroll.Viewport.Height - 8 - 1, $"{nome}: a página tem {root.Bounds.Height} de {scroll.Viewport.Height}");

        // Os 6 quadros, na ordem do modelo, com a altura deles (sem vão esticado no meio).
        var tiles = view.GetVisualDescendants().OfType<Tile>().ToList();
        Assert.Equal(Quadros, tiles.Select(t => t.Title));
        foreach (var t in tiles)
            Assert.True(t.Bounds.Height <= 250, $"{nome}: o quadro {t.Title} tem {t.Bounds.Height} de altura (vão esticado)");

        // A grade: 5 padrões, cada um com uma célula por passada.
        var cartao = view.FindControl<Border>("MatrixCard")!;
        var linhas = view.FindControl<ItemsControl>("MatrixRows")!;
        var celulas = linhas.GetVisualDescendants().OfType<Panel>().Where(p => p.Classes.Contains("cl")).ToList();
        Assert.Equal(5 * vm.SelectedPasses, celulas.Count);
        Assert.All(celulas, c => Assert.True(c.Bounds.Height >= 34 - 0.5, $"{nome}: célula com {c.Bounds.Height}"));

        var baixo = Baixo(pagina, janela);
        var pentes = view.FindControl<Border>("Sticks")!;
        if (cabe)
        {
            // Em 1920 a página enche a altura útil (menos com o aviso aberto) e não rola.
            Assert.Equal(admin ? GpuViewTests.AlturaUtil1920 : AlturaComAviso, pagina.Bounds.Height, 1);
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            // Sem faixa vazia: a grade e o cartão dos pentes terminam no fim da página (só a margem de 8).
            Assert.True(Baixo(cartao, janela) >= baixo - 8 - 1 && Baixo(cartao, janela) <= baixo + 0.5, $"{nome}: a grade termina em {Baixo(cartao, janela)}, a página em {baixo}");
            Assert.True(Baixo(pentes, janela) >= baixo - 8 - 1, $"{nome}: sobra espaço embaixo dos pentes");
        }
        else
        {
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{nome}: a página deveria rolar");
        }

        // Nada cortado: o rodapé de cada quadro (o selo inteiro, que quebra linha), as linhas da grade e as partes do
        // cartão dos pentes terminam dentro dos seus cartões.
        foreach (var t in tiles)
        {
            var rodape = t.GetVisualDescendants().OfType<ContentPresenter>().Single(c => ReferenceEquals(c.Content, t.Footer));
            var dentro = t.TranslatePoint(new Point(0, t.Bounds.Height - t.Padding.Bottom), janela)!.Value.Y;
            Assert.True(rodape.Bounds.Height >= rodape.DesiredSize.Height - 0.5 && Baixo(rodape, janela) <= dentro + 0.5,
                $"{nome}: o quadro {t.Title} corta o rodapé ({Baixo(rodape, janela)} de {dentro})");
        }
        var selo = view.FindControl<TextBlock>("Badge")!;
        Assert.Equal((TextWrapping.Wrap, TextTrimming.None), (selo.TextWrapping, selo.TextTrimming));
        Assert.True(selo.Bounds.Height >= selo.DesiredSize.Height - 0.5, $"{nome}: o selo é cortado");
        Assert.True(Baixo(celulas[^1], janela) <= Dentro(cartao, janela) + 0.5, $"{nome}: a grade corta a última linha");
        // Nenhum texto da grade nem dos quadros é cortado (nem com reticências).
        var textos = cartao.GetVisualDescendants().Concat(tiles.SelectMany(t => t.GetVisualDescendants())).OfType<TextBlock>().ToList();
        var cortados = textos.Where(Cortado).Select(t => $"\"{t.Text}\" ({t.Bounds.Width:0} de largura)").ToList();
        Assert.True(cortados.Count == 0, $"{nome}: textos cortados: {string.Join(", ", cortados)}");
        foreach (var pn in linhas.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("pn")))
            Assert.True(pn.Bounds.Height >= pn.DesiredSize.Height - 0.5, $"{nome}: o nome do padrão é cortado ({pn.Bounds.Height} de {pn.DesiredSize.Height})");
        var grade = (Grid)pentes.Child!;
        foreach (var filho in grade.Children)
            Assert.True(filho.Bounds.Height >= filho.DesiredSize.Height - 0.5 && Baixo(filho, janela) <= Dentro(pentes, janela) + 0.5,
                $"{nome}: {filho.GetType().Name} corta no cartão dos pentes ({Baixo(filho, janela)} de {Dentro(pentes, janela)})");

        // O botão principal fica na tela sem rolar.
        var botao = vm.IsChecking ? view.FindControl<Button>("StopButton")! : view.FindControl<Button>("StartButton")!;
        Assert.True(botao.IsEffectivelyVisible && botao.IsEffectivelyEnabled);
        Assert.True(Baixo(botao, janela) <= Math.Min(baixo, h), $"{nome}: o botão sai da tela");

        conferir?.Invoke(view, janela);

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();

        // Saiu da tela: ela não escuta mais o ViewModel.
        Assert.False(view.Listening);
    }

    private static void Rodando(MemoryView view, ShellView janela)
    {
        // O topo do teste rodando: o que está conferindo, os erros e o Parar.
        Assert.False(view.FindControl<Grid>("IdleTop")!.IsVisible);
        Assert.Equal("passada 1 de 3, padrão 3 de 5: Bits andando", view.FindControl<TextBlock>("Status")!.Text);
        Assert.Equal("0", view.FindControl<TextBlock>("ErrCount")!.Text);

        var tiles = view.GetVisualDescendants().OfType<Tile>().ToList();
        Assert.Equal(("0", "7,5", "31", "1", "3", "0,13"), (tiles[0].Value, tiles[1].Value, tiles[2].Value, tiles[3].Value, tiles[4].Value, tiles[5].Value));
        Assert.Equal(["GB", "min", "de 3", "de 5", "GB/s"], tiles.Skip(1).Select(t => t.Unit));
        // Os tracinhos: 3 passadas e 5 padrões.
        Assert.Equal(3, view.FindControl<ItemsControl>("PassSteps")!.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("step")));
        var padroes = view.FindControl<ItemsControl>("PatternSteps")!.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("step")).ToList();
        Assert.Equal([true, true, false, false, false], padroes.Select(b => b.Classes.Contains("done")));
        Assert.Contains("now", padroes[2].Classes);

        // A grade: 2 feitas, 1 conferindo com a barra, 12 tracejadas (falta).
        var celulas = view.FindControl<ItemsControl>("MatrixRows")!.GetVisualDescendants().OfType<Panel>().Where(p => p.Classes.Contains("cl")).ToList();
        Assert.Equal(2, celulas.Count(c => c.Classes.Contains("done")));
        var agora = Assert.Single(celulas, c => c.Classes.Contains("run"));
        // Larga: a barra do padrão; estreita (1366): só "40%".
        if (view.NarrowCells)
            Assert.Equal("40%", agora.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("short")).Text);
        else
            Assert.True(agora.GetVisualDescendants().OfType<ProgressBar>().Single().IsEffectivelyVisible);
        Assert.Equal(12, celulas.Count(c => c.GetVisualDescendants().OfType<Rectangle>().Any(r => r.Classes.Contains("cldash") && r.IsEffectivelyVisible)));

        // Os pentes: A1 vazio tracejado, B1, C1 e D1 com o "rodando a 2400" em laranja.
        var slots = view.FindControl<ItemsControl>("SlotList")!;
        var tracejados = slots.GetVisualDescendants().OfType<Rectangle>().Where(r => r.Classes.Contains("dash")).ToList();
        Assert.Single(tracejados, r => r.IsEffectivelyVisible);
        var lentos = slots.GetVisualDescendants().OfType<TextBlock>().SelectMany(t => t.Inlines ?? []).OfType<Run>()
            .Where(r => r.Text == "rodando a 2400").ToList();
        Assert.Equal(3, lentos.Count);
        var laranja = (ISolidColorBrush)Application.Current!.FindResource("Afs.Warn")!;
        Assert.All(lentos, r => Assert.Equal(laranja.Color, ((ISolidColorBrush)r.Foreground!).Color));
        Assert.Equal("18,6 GB", view.FindControl<TextBlock>("Free")!.Text);
        Assert.Contains("ok", view.FindControl<Border>("Last")!.Classes);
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
            // A conferência de texto cortado acha reticências e texto maior que o espaço.
            var comReticencias = new TextBlock { Text = "cada pedaço guarda o próprio endereço", Width = 60, TextTrimming = TextTrimming.CharacterEllipsis };
            var semEspaco = new TextBlock { Text = "cada pedaço guarda o próprio endereço", Width = 60 };
            var cabe = new TextBlock { Text = "ok", Width = 60 };
            foreach (var t in new[] { comReticencias, semEspaco, cabe })
            {
                var janelaDeTeste = new Window { Content = t, Width = 200, Height = 100 };
                janelaDeTeste.Show();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(t != cabe, Cortado(t));
                janelaDeTeste.Close();
            }

            // Antes de qualquer teste: sem último teste, a grade toda esperando, sem vazio.
            var ocioso = NovoVm((_, _, _) => Task.FromException<MemoryCheckResult>(new InvalidOperationException("não roda")), comUltimo: false);
            ocioso.RefreshSummary();
            Tela(ocioso, "memoria-ocioso-1920", 1920, 1040, cabe: true, temp, conferir: (view, _) =>
            {
                Assert.DoesNotContain("ok", view.FindControl<Border>("Last")!.Classes);
                Assert.Equal("Aperte Iniciar para começar", view.FindControl<TextBlock>("Badge")!.Text);
                Assert.False(view.FindControl<TextBlock>("Verdict")!.IsVisible);
            });
            Tela(ocioso, "memoria-ocioso-1366", 1366, 768, cabe: false, temp);

            var (vm, rodando) = TesteRodando();
            Tela(vm, "memoria-1920", 1920, 1040, cabe: true, temp, conferir: Rodando);
            Tela(vm, "memoria-1920-aviso", 1920, 1040, cabe: true, temp, admin: false, conferir: Rodando);
            Tela(vm, "memoria-1366", 1366, 768, cabe: false, temp, conferir: Rodando);

            // Parado no meio: o topo volta para as passadas e o Iniciar, com o resultado; nada fica como "agora".
            Parar(vm, rodando);
            void Parado(MemoryView view, ShellView _)
            {
                Assert.False(view.FindControl<Button>("StopButton")!.IsEffectivelyVisible);
                Assert.Equal("Interrompido", view.FindControl<TextBlock>("Verdict")!.Text);
                Assert.Equal("Teste de memória parado pelo usuário.", view.FindControl<TextBlock>("ResultText")!.Text);
                var passadas = view.FindControl<ItemsControl>("Passes")!.GetVisualDescendants().OfType<Button>().ToList();
                Assert.Equal(["1", "3", "5"], passadas.Select(b => b.Content as string ?? b.Content?.ToString()));
                Assert.Contains("on", passadas[1].Classes);
                Assert.DoesNotContain(view.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("step") && b.Classes.Contains("now"));
                var celulas = view.FindControl<ItemsControl>("MatrixRows")!.GetVisualDescendants().OfType<Panel>().Where(p => p.Classes.Contains("cl")).ToList();
                Assert.DoesNotContain(celulas, c => c.Classes.Contains("run"));
                Assert.Single(celulas, c => c.Classes.Contains("stop"));
                // A velocidade da RAM não aparece nesta tela.
                Assert.DoesNotContain(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text is { } s && (s.Contains("Latência") || s.Contains("Velocidade da RAM")));
            }
            Tela(vm, "memoria-parado-1920", 1920, 1040, cabe: true, temp, conferir: Parado);
            Tela(vm, "memoria-parado-1366", 1366, 768, cabe: false, temp, conferir: Parado);

            // Com erro: o selo longo quebra linha inteiro em 1366, e a célula do padrão 2 fica vermelha.
            var (comErro, rodandoComErro) = TesteRodando(erros: 3);
            void ComErro(MemoryView view, ShellView _)
            {
                Assert.Equal("Achou erro: a memória tem defeito ou está instável", view.FindControl<TextBlock>("Badge")!.Text);
                var celulas = view.FindControl<ItemsControl>("MatrixRows")!.GetVisualDescendants().OfType<Panel>().Where(p => p.Classes.Contains("cl")).ToList();
                Assert.Contains("err", celulas[3].Classes); // padrão 2, passada 1 (3 colunas por linha)
            }
            Tela(comErro, "memoria-erro-1366", 1366, 768, cabe: false, temp, conferir: ComErro);
            Parar(comErro, rodandoComErro);
            // 5 passadas em 1366: células estreitas, só a forma curta, nada cortado; o PNG mostra a grade.
            var (cinco, rodandoCinco) = TesteRodando(passadas: 5);
            Tela(cinco, "memoria-5passadas-1366", 1366, 768, cabe: false, temp, rolarAteGrade: true, conferir: (view, _) =>
            {
                Assert.True(view.NarrowCells);
                Assert.Equal(["Padrão", "Passada 1", "Passada 2", "Passada 3", "Passada 4", "Passada 5"], cinco.MatrixColumns);
                var curtos = view.FindControl<ItemsControl>("MatrixRows")!.GetVisualDescendants().OfType<TextBlock>()
                    .Where(t => t.Classes.Contains("short") && t.IsEffectivelyVisible).Select(t => t.Text).ToList();
                Assert.Equal(25, curtos.Count);
                Assert.Equal(["sem erro", "falta", "falta", "falta", "falta", "sem erro", "falta"], curtos.Take(7));
                Assert.Equal("40%", curtos[10]);
            });
            Tela(cinco, "memoria-5passadas-1920", 1920, 1040, cabe: true, temp, conferir: (view, _) => Assert.False(view.NarrowCells));
            Parar(cinco, rodandoCinco);

            Tela(comErro, "memoria-erro-parado-1366", 1366, 768, cabe: false, temp,
                conferir: (view, _) => Assert.Equal("Com erros", view.FindControl<TextBlock>("Verdict")!.Text));
        }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);
}
