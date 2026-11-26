using System.Collections.Concurrent;
using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

/// <summary>Placa de vídeo falsa para o teste: não abre janela nenhuma, só devolve o FPS que o teste mandar.</summary>
internal sealed class FakeGpuLoad : IGpuLoad
{
    public bool Running { get; private set; }
    public bool ClosedByUser => false;
    public string? Error => null;
    public string? AdapterUsed => "NVIDIA GeForce RTX 5060";
    public double Fps { get; set; }
    public void Start(GpuIntensity intensity, string? adapterName) => Running = true;
    public void Stop() => Running = false;
    public IReadOnlyList<double> DrainFrameTimes() => [];
}

/// <summary>
/// Testes > Ao vivo dentro do programa (ShellView), com o teste "Padrão: PC inteiro" rodando no minuto 6 de 14 no PC
/// do Lucas (Xeon E5-2667 v4 e RTX 5060). As cargas são falsas: nada é estressado de verdade.
/// </summary>
[Collection("Headless")]
public sealed class TestsViewTests
{
    // Escala fixa de cada linha, pelo título do quadro (docs/design-salvo/testes/testes-ao-vivo-quadros.html).
    private static readonly Dictionary<string, (double Min, double Max)> Escalas = new()
    {
        ["Processador, temperatura"] = (30, 100),
        ["Placa de vídeo, temperatura"] = (30, 100),
        ["FPS da cena"] = (0, 300),
        ["Processador, uso"] = (0, 105),
        ["Placa de vídeo, uso"] = (0, 105),
        ["Placa de vídeo, clock"] = (0, 3200),
        ["Processador, consumo"] = (0, 160),
        ["Placa de vídeo, consumo"] = (0, 160),
        ["Processador, clock"] = (0, 4),
    };

    /// <summary>
    /// Começa o teste com cargas falsas e entrega 6 minutos e 12 segundos de leituras, uma por segundo. O relógio dos
    /// limites de tempo é falso, então o teste não para sozinho enquanto a tela é desenhada.
    /// </summary>
    internal static (TestsViewModel Vm, ConcurrentQueue<Action> Fila, Task Rodando) TesteRodando(TempPaths temp)
    {
        var placa = new FakeGpuLoad();
        var runner = new TestRunner(new NullCpuRam(), placa, new NoErrors(), new FakeTimeProvider(DateTimeOffset.Now));
        var fila = new ConcurrentQueue<Action>();
        var vm = new TestsViewModel(runner, new SettingsStore(temp.Paths), () => null, fila.Enqueue);
        vm.Selected = vm.Profiles.Single(p => p.Profile.Id == "padrao-completo");
        var rodando = vm.StartCommand.ExecuteAsync(null);
        Assert.True(vm.IsRunning);

        var sorte = new Random(7);
        double R() => sorte.NextDouble() - 0.5;
        var t0 = DateTimeOffset.Now;
        for (var t = 0; t <= 372; t++)
        {
            placa.Fps = 236 + R() * 14;
            runner.Feed(TestsViewModelTests.Leitura(t0.AddSeconds(t),
                cpuT: 42 + 33 * (1 - Math.Exp(-t / 70.0)) + R() * 2.2,
                gpuT: 38 + 31 * (1 - Math.Exp(-t / 60.0)) + R() * 1.8,
                cpuU: 100 - sorte.NextDouble() * 1.5,
                gpuU: t < 3 ? 3 : 98 + sorte.NextDouble() * 1.5,
                cpuW: 112 + R() * 8,
                gpuW: t < 3 ? 15 : 138 + R() * 6,
                cpuMhz: 3180 + R() * 60,
                gpuMhz: t < 3 ? 210 : 2805 + R() * 40));
            Assert.True(SpinWait.SpinUntil(() => runner.Pending == 0, 5000), "o teste não processou a leitura");
        }
        while (fila.TryDequeue(out var a))
            a();
        Dispatcher.UIThread.RunJobs();
        return (vm, fila, rodando);
    }

    /// <summary>Altura da página em 1920x1040 com o aviso de administrador aberto (a faixa amarela no topo).</summary>
    private const double AlturaComAviso = 792;

    private static (ShellView Janela, TestsView View, ContentControl Pagina) Shell(TestsViewModel vm, int w, int h, TempPaths temp, bool admin = true)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        // A aba Memória RAM existe no programa: com ela as abas em pílula aparecem, como no programa de verdade.
        var memoria = new MemoryViewModel(() => null, _ => Task.FromResult(new MemorySpeedResult(0, 0, 0, 0)),
            (_, _, _) => Task.FromException<MemoryCheckResult>(new InvalidOperationException("não roda no teste")), a => a());
        var shell = new ShellViewModel(() => admin, hw, new SensorsViewModel(a => a()), tests: vm, memory: memoria);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Testes");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Ao vivo");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<TestsViewModel>((_, _) => new TestsView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var view = janela.GetVisualDescendants().OfType<TestsView>().Single();
        var pagina = janela.GetVisualDescendants().OfType<ContentControl>().First(c => c.Content is TestsViewModel);
        return (janela, view, pagina);
    }

    private static double Baixo(Control c, Visual janela) => c.TranslatePoint(new Point(0, c.Bounds.Height), janela)!.Value.Y;

    private static void Tela(TestsViewModel vm, string nome, int w, int h, bool cabe, TempPaths temp, bool admin = true)
    {
        var (janela, view, pagina) = Shell(vm, w, h, temp, admin);
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");

        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var root = view.FindControl<Grid>("Root")!;
        Assert.Equal(cabe, view.FitsHeight);
        Assert.True(root.Bounds.Height >= scroll.Viewport.Height - 8 - 1, $"{nome}: a página tem {root.Bounds.Height} de {scroll.Viewport.Height}");

        // O topo do teste rodando, com o tempo que falta e o Parar.
        var parar = view.FindControl<Button>("StopButton")!;
        Assert.True(parar.IsEffectivelyVisible && parar.IsEffectivelyEnabled);
        Assert.False(view.FindControl<Grid>("IdleTop")!.IsVisible);
        Assert.Equal("7:48", view.FindControl<TextBlock>("Clock")!.Text);
        var barras = view.FindControl<Grid>("StageBars")!;
        Assert.Equal([120.0, 600.0, 120.0], barras.ColumnDefinitions.Select(c => c.Width.Value));

        // Os 9 quadros, cada um com a escala fixa da linha dele e escutando o anel só enquanto está na tela.
        var tiles = view.GetVisualDescendants().OfType<Tile>().ToList();
        Assert.Equal(9, tiles.Count);
        Assert.Equal(Escalas.Keys.Order(), tiles.Select(t => t.Title!).Order());
        foreach (var t in tiles)
        {
            Assert.Equal(Escalas[t.Title!], (t.SparkMin, t.SparkMax));
            Assert.NotNull(t.Value);
            Assert.Equal(TestsViewModel.LastMinutePoints, t.Spark!.Count);
            var linha = t.GetVisualDescendants().OfType<SparkLine>().Single();
            Assert.Equal(1, linha.AssinaturasAtivas);
        }

        var baixo = Baixo(pagina, janela);
        if (cabe)
        {
            // Em 1920 a página enche a altura útil (menos com o aviso aberto), não rola, e o Parar e os quadros ficam
            // inteiros na tela.
            Assert.Equal(h < 1040 ? h - 197 : admin ? GpuViewTests.AlturaUtil1920 : AlturaComAviso, pagina.Bounds.Height, 1);
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            Assert.True(Baixo(parar, janela) <= baixo, $"{nome}: o Parar sai da página");
            foreach (var t in tiles)
                Assert.True(Baixo(t, janela) <= baixo + 0.5, $"{nome}: o quadro {t.Title} termina em {Baixo(t, janela)}, a página em {baixo}");
            // Sem faixa vazia: os quadros de baixo terminam no fim da página (só a margem de 8).
            Assert.True(tiles.Max(t => Baixo(t, janela)) >= baixo - 8 - 1, $"{nome}: sobra espaço embaixo dos quadros");
        }
        else
        {
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{nome}: a página deveria rolar");
        }

        // Nenhum quadro corta o conteúdo: o rodapé (a régua e o "até o limite") termina dentro do quadro, e a linha
        // nunca fica menor que o mínimo dela. Vale também rolando (1366).
        foreach (var t in tiles)
        {
            var rodape = t.GetVisualDescendants().OfType<ContentPresenter>().Single(c => ReferenceEquals(c.Content, t.Footer));
            var dentro = t.TranslatePoint(new Point(0, t.Bounds.Height - t.Padding.Bottom), janela)!.Value.Y;
            Assert.True(rodape.Bounds.Height >= rodape.DesiredSize.Height - 0.5 && Baixo(rodape, janela) <= dentro + 0.5,
                $"{nome}: o quadro {t.Title} corta o rodapé ({Baixo(rodape, janela)} de {dentro})");
            var linha = t.GetVisualDescendants().OfType<SparkLine>().Single();
            Assert.True(linha.Bounds.Height >= 30 - 0.5, $"{nome}: a linha do quadro {t.Title} tem {linha.Bounds.Height}");
        }
        // O Parar fica à vista sem rolar.
        Assert.True(Baixo(parar, janela) <= Math.Min(baixo, h), $"{nome}: o Parar sai da tela");

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();

        // Saiu da tela: ninguém mais escuta os anéis nem as etapas.
        foreach (var anel in new[] { vm.CpuTempSpark, vm.GpuTempSpark, vm.FpsSpark, vm.CpuLoadSpark, vm.GpuLoadSpark, vm.GpuClockSpark, vm.CpuPowerSpark, vm.GpuPowerSpark, vm.CpuClockSpark })
            Assert.Equal(0, anel.Listeners);
        Assert.Equal(0, view.StageListeners);
    }

    [Fact]
    public Task TestesAoVivo_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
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
            var (vm, fila, rodando) = TesteRodando(temp);
            Assert.Equal("Tudo dentro do limite. O AfsBench para sozinho se o processador chegar a 85 °C ou a placa de vídeo a 83 °C.", vm.LimitText);
            Assert.Equal("Teste, agora (5:48)", vm.Stages[1].Label);
            Tela(vm, "testes-ao-vivo-1920", 1920, 1040, cabe: true, temp);
            Tela(vm, "testes-ao-vivo-1920-aviso", 1920, 1040, cabe: true, temp, admin: false);
            // A menor altura que ainda cabe sem rolar (página de 733): nada cortado, linha com 30 ou mais.
            Tela(vm, "testes-ao-vivo-1920-minimo", 1920, 930, cabe: true, temp);
            Tela(vm, "testes-ao-vivo-1366", 1366, 768, cabe: false, temp);

            // Parar: o teste termina como interrompido, e o resultado fica no lugar dos quadros.
            vm.StopCommand.Execute(null);
            Assert.True(SpinWait.SpinUntil(() =>
            {
                while (fila.TryDequeue(out var a)) a();
                Dispatcher.UIThread.RunJobs();
                return rodando.IsCompleted;
            }, 5000), "o teste não parou");
            Assert.False(vm.IsRunning);
            Assert.Equal("Interrompido", vm.Result!.OutcomeText);
            Assert.True(vm.ShowingResult);
            Assert.Contains(vm.Result.Rows, r => r.Name == "Temperatura do processador");

            // Parado, com o resultado: o topo mostra o Iniciar, e o resultado cabe no lugar dos quadros.
            var (janela, view, pagina) = Shell(vm, 1920, 1040, temp);
            var (bmp, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
            var iniciar = view.FindControl<Button>("StartButton")!;
            Assert.True(iniciar.IsEffectivelyVisible && iniciar.IsEffectivelyEnabled);
            Assert.False(view.FindControl<Button>("StopButton")!.IsEffectivelyVisible);
            var cartao = view.FindControl<Border>("ResultCard")!;
            Assert.True(cartao.IsEffectivelyVisible && Baixo(cartao, janela) <= Baixo(pagina, janela) + 0.5);
            Assert.False(view.FindControl<Grid>("Tiles")!.IsVisible);
            // As linhas da tabela dividem a altura do cartão: sem faixa vazia embaixo.
            var linhas = view.FindControl<ItemsControl>("ResultRows")!;
            var ultima = linhas.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("tr")).Last();
            var fim = cartao.TranslatePoint(new Point(0, cartao.Bounds.Height - cartao.Padding.Bottom), janela)!.Value.Y;
            Assert.True(Baixo(ultima, janela) >= fim - 24, $"resultado: a última linha termina em {Baixo(ultima, janela)}, o cartão em {fim}");
            MachineArtTests.Salvar(bmp, "testes-resultado-1920");
            bmp.Dispose();

            vm.ShowLiveCommand.Execute(null);
            Assert.True(vm.ResultHidden);
            Dispatcher.UIThread.RunJobs();
            Assert.True(view.FindControl<Grid>("Tiles")!.IsVisible);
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
