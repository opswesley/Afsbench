using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Optimization;
using AfsBench.Core.Sensors;
using AfsBench.Core.Storage;
using AfsBench.Windows.Optimization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32;
using System.Globalization;

namespace AfsBench.App.Tests;

/// <summary>
/// Ferramentas > Otimização: a tela dentro do programa, nas duas larguras. Nada aqui mexe no PC: os ajustes e os programas
/// são falsos, a memória é um contador, e o HAGS e a inicialização usam uma chave de teste do usuário e uma pasta temporária.
/// </summary>
[Collection("Headless")]
public sealed class OptimizationViewTests
{
    private sealed class FakeTweak(string id, string name, string description, List<string> log, bool defaultOn = true) : ITweak
    {
        public string Id => id;
        public string Name => name;
        public string Description => description;
        public bool DefaultOn => defaultOn;
        public string? Capture() => "antes";
        public string? Apply() { log.Add("ajuste:" + id); return null; }
        public void Restore(string? captured) => log.Add("volta:" + id);
    }

    private sealed class FakeApps(List<string> log) : IBackgroundApps
    {
        public static readonly RunningApp[] Abertos =
        [
            new("OneDrive", "OneDrive", @"C:\Programas\OneDrive.exe", 180L << 20, false, true, "sincroniza arquivos (usa disco e internet)"),
            new("Teams", "Microsoft Teams", @"C:\Programas\Teams.exe", 420L << 20, false, true, "chamadas e chat"),
            new("Widgets", "Widgets do Windows", @"C:\Programas\Widgets.exe", 160L << 20, false, true, "notícias e clima"),
            new("YourPhone", "Vincular ao Celular", @"C:\Programas\YourPhone.exe", 95L << 20, false, true, "notificações do celular"),
            new("Cortana", "Pesquisa do Windows", @"C:\Programas\Search.exe", 140L << 20, false, true, "pesquisa em segundo plano"),
            new("Edge", "Microsoft Edge", @"C:\Programas\msedge.exe", 640L << 20, true, true, "navegador, 6 janelas"),
            new("chrome", "Google Chrome", @"C:\Programas\chrome.exe", 1800L << 20, true, false, "12 abas abertas"),
            new("Code", "Visual Studio Code", @"C:\Programas\Code.exe", 760L << 20, true, false, "editor de código"),
            new("Notepad++", "Notepad++", @"C:\Programas\npp.exe", 90L << 20, true, false, "editor de texto"),
        ];

        public IReadOnlyList<RunningApp> List() => Abertos;
        public IReadOnlyList<ClosedApp> Close(IEnumerable<RunningApp> apps)
        {
            var fechados = apps.Select(a => new ClosedApp(a.ProcessName, a.Path)).ToList();
            log.AddRange(fechados.Select(f => "fecha:" + f.ProcessName));
            return fechados;
        }
        public void Reopen(ClosedApp app) => log.Add("reabre:" + app.ProcessName);
        public IReadOnlyList<KeptApp> ProtectedOpen() =>
        [
            new("OBS, Discord, Spotify", "Sua live e o áudio dela: fechar derruba a transmissão, a voz ou a música."),
            new("Steam", "Loja, launcher ou anti-cheat: fechar pode derrubar o jogo aberto ou impedir de entrar na partida."),
            new("NVIDIA, PawnIO", "Driver de vídeo e sensores: fechar pode tirar o controle da placa ou a leitura de temperatura."),
            new("HopToDesk", "Acesso remoto: fechar corta o controle do PC de longe."),
            new("Cloudflare WARP", "Acesso remoto: VPN."),
        ];
    }

    /// <summary>O modelo da tela com tudo falso: o diário e o original do HAGS ficam numa pasta temporária.</summary>
    internal sealed class Mundo : IDisposable
    {
        private readonly string chave = @"Software\AfsBenchTestes\" + Guid.NewGuid().ToString("N");
        private readonly string pasta = Path.Combine(Path.GetTempPath(), "afsbench-otim-tests", Guid.NewGuid().ToString("N"));
        public TempPaths Temp { get; } = new();
        public List<string> Log { get; } = [];
        public int Liberacoes { get; private set; }
        public RegistryKey Hags { get; }
        public RegistryKey Usuario { get; }
        public OptimizationViewModel Vm { get; }

        // O texto de verdade dos ajustes (duas a três linhas cada): com frase curta de mentira o corte nunca aparecia.
        private string Real(string nome) => WindowsTweaks.All(Usuario).FirstOrDefault(t => t.Name == nome)?.Description
            ?? "Jogos DirectX 10 e 11 em janela ou \"sem bordas\" passam a usar o jeito moderno de mostrar a imagem: menos atraso, e o overlay continua aparecendo.";

        public Mundo()
        {
            Hags = Registry.CurrentUser.CreateSubKey(chave + @"\hags");
            Usuario = Registry.CurrentUser.CreateSubKey(chave + @"\usuario");
            var maquina = Registry.CurrentUser.CreateSubKey(chave + @"\maquina");
            var maquina32 = Registry.CurrentUser.CreateSubKey(chave + @"\maquina32");
            Directory.CreateDirectory(pasta);
            using (var run = Usuario.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                foreach (var n in new[] { "Steam", "Discord", "OneDrive", "Spotify", "Radmin VPN", "NVIDIA Broadcast", "HopToDesk" })
                    {
                    // Na imagem do README o programa "existe" (arquivo vazio numa pasta temporária).
                    var exe = $@"C:\Nada\{n}.exe";
                    if (Environment.GetEnvironmentVariable("AFSBENCH_README") == "1")
                        File.WriteAllBytes(exe = Path.Combine(pasta, n + ".exe"), []);
                    run.SetValue(n, exe + " -silent");
                }
            var sessao = new OptimizationSession(new OptimizationJournalStore(Temp.Paths),
            [
                new FakeTweak("energia", "Plano de energia: Alto desempenho", Real("Plano de energia: Alto desempenho"), Log),
                new FakeTweak("jogo", "Modo de Jogo do Windows", Real("Modo de Jogo do Windows"), Log),
                new FakeTweak("xbox", "Desligar a gravação em segundo plano do Xbox", Real("Desligar a gravação em segundo plano do Xbox"), Log),
                new FakeTweak("fso", "Otimização para jogos em janela", Real("Otimização para jogos em janela"), Log),
                new FakeTweak("mouse", "Desligar a aceleração do mouse", Real("Desligar a aceleração do mouse"), Log, defaultOn: false),
            ], new FakeApps(Log), TimeProvider.System);
            Vm = new OptimizationViewModel(sessao, null, null,
                () => { Liberacoes++; return (6L << 30, null); }, new StartupPrograms(Usuario, maquina, maquina32, pasta, null))
            {
                // 24 GB: 10 em uso, 14 disponíveis, dos quais 6 em espera e 8 livres.
                MemoryUsage = () => (24L << 30, 14L << 30),
                StandbyBytes = () => 6L << 30,
                Hags = new HagsSetting(Temp.Paths, Hags),
            };
        }

        public void Dispose()
        {
            Hags.Dispose();
            Usuario.Dispose();
            Registry.CurrentUser.DeleteSubKeyTree(chave, throwOnMissingSubKey: false);
            if (Directory.Exists(pasta))
                Directory.Delete(pasta, true);
            Temp.Dispose();
        }
    }

    private static void Bombear(Func<bool> pronto)
    {
        for (var i = 0; !pronto() && i < 2000; i++)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
        Dispatcher.UIThread.RunJobs();
        Assert.True(pronto());
    }

    private static (ShellView Janela, OptimizationView View) Shell(OptimizationViewModel vm, int w, int h, TempPaths temp, bool aviso = false)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        // Com aviso de administrador aberto a página perde uns 56 de altura.
        var shell = new ShellViewModel(() => !aviso, hw, new SensorsViewModel(a => a()), optimization: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Ferramentas");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Otimização");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<OptimizationViewModel>((_, _) => new OptimizationView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<OptimizationView>().Single());
    }

    private static void ComRework(Action corpo) => MachineArtTests.ComTemaDeVerdade(() =>
    {
        var app = Application.Current!;
        var icones = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") };
        var fluent = new FluentTheme();
        var rework = new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") };
        app.Resources.MergedDictionaries.Add(icones);
        app.Styles.Add(fluent);
        app.Styles.Add(rework);
        try { corpo(); }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    });

    private static Button Botao(Control raiz, string texto) => raiz.GetVisualDescendants().OfType<Button>()
        .First(b => b.IsEffectivelyVisible && (b.Content as string == texto || b.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == texto)));

    private static void Clicar(Button b)
    {
        Assert.True(b.IsEffectivelyEnabled, "botão desligado");
        b.Command!.Execute(b.CommandParameter);
        Dispatcher.UIThread.RunJobs();
    }

    private static double Baixo(Control c, Visual raiz) => c.TranslatePoint(new Point(0, c.Bounds.Height), raiz)!.Value.Y;

    private static void Tela(int w, int h, string nome, bool cabe, bool aviso = false, bool salvar = true)
    {
        using var mundo = new Mundo();
        var vm = mundo.Vm;
        Bombear(() => vm.Apps.Count == FakeApps.Abertos.Length && !vm.IsBusy);
        var (janela, view) = Shell(vm, w, h, mundo.Temp, aviso);
        janela.UpdateLayout();

        // Altura: em tela alta a página enche a janela e não rola; em tela baixa ela rola e nada é cortado.
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var root = view.FindControl<Grid>("Root")!;
        Assert.Equal(cabe, view.FitsHeight);
        if (cabe)
        {
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            Assert.True(root.Bounds.Height >= scroll.Viewport.Height - 8 - 1, $"{nome}: a página tem {root.Bounds.Height} de {scroll.Viewport.Height}");
        }
        else
        {
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{nome}: devia rolar");
        }

        // Os cinco quadros existem, ficam dentro da página e as colunas se alinham embaixo.
        var quadros = view.FindControl<Grid>("Quadros")!;
        var cartoes = quadros.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("rcard")).ToList();
        Assert.Equal(5, cartoes.Count);
        var fundo = Baixo(quadros, root);
        foreach (var c in cartoes.Where(c => c.Name is "Memoria" or "Inicio"))
            Assert.Equal(fundo, Baixo(c, root), 1.5);
        Assert.All(cartoes, c => Assert.True(c.Bounds.Width > 250, $"{nome}: quadro com {c.Bounds.Width} de largura"));

        // Sem espaço vazio grande: as 5 linhas de ajustes se repartem até o fim do quadro, e as listas enchem a altura delas.
        var ajustes = view.FindControl<ItemsControl>("Ajustes")!;
        var linhas = ajustes.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("orow")).ToList();
        Assert.Equal(5, linhas.Count);
        var cartaoAjustes = ajustes.GetVisualAncestors().OfType<Border>().First(b => b.Classes.Contains("rcard"));
        Assert.True(Baixo(cartaoAjustes, root) - Baixo(linhas[^1], root) <= 16 + 8 + 1, $"{nome}: sobra vazio embaixo dos ajustes");
        if (cabe)
        {
            foreach (var lista in new[] { view.FindControl<ScrollViewer>("ListaApps")!, view.FindControl<ScrollViewer>("ListaInicio")! })
                Assert.True(lista.Extent.Height >= lista.Viewport.Height - 60, $"{nome}: lista com {lista.Extent.Height} em {lista.Viewport.Height}");
        }

        // As frases cabem: nenhuma linha de lista passa da largura do quadro dela.
        foreach (var c in cartoes)
            foreach (var t in c.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("orow")))
                Assert.True(t.Bounds.Width <= c.Bounds.Width, $"{nome}: linha mais larga que o quadro");

        if (salvar)
        {
            var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
            Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
            MachineArtTests.Salvar(bmp, nome);
            bmp.Dispose();
        }

        // Barra da memória: 9,8 GB em uso e 6,2 em espera de 24 GB.
        Assert.Equal("10 GB em uso", vm.MemInUseText);
        Assert.Equal("6 GB em espera", vm.MemStandbyText);
        Assert.Equal("8 GB livres", vm.MemFreeText);
        Assert.Equal(100.0 * 10 / 24, vm.MemInUsePct, 0.01);
        Assert.Equal(100.0 * 16 / 24, vm.MemStandbyEndPct, 0.01);
        Assert.Equal("7 de 7 abrem sozinhos", vm.StartupSummary);

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Otimizacao_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        Tela(1920, 1040, "ferramentas-otimizacao-1920", cabe: true);
        Tela(1366, 768, "ferramentas-otimizacao-1366", cabe: false);
        // Aviso de administrador aberto: 1920x985 dá uns 785 à página. Ela rola, mas nada é cortado.
        Tela(1920, 985, "ferramentas-otimizacao-1920-aviso", cabe: false, aviso: true, salvar: false);
    }), TestContext.Current.CancellationToken);

    /// <summary>Faz a letra crescer como numa configuração de texto maior do Windows (só o texto, a janela fica igual).</summary>
    private static void AumentarLetra(Visual raiz, double escala)
    {
        foreach (var t in raiz.GetVisualDescendants().OfType<TextBlock>())
        {
            t.FontSize *= escala;
            if (!double.IsNaN(t.LineHeight))
                t.LineHeight *= escala;
        }
    }

    private static void Assentar(Window janela)
    {
        for (var i = 0; i < 4; i++)
        {
            Dispatcher.UIThread.RunJobs();
            janela.UpdateLayout();
        }
    }

    /// <summary>Todo texto fica dentro da linha e do quadro onde mora (a lista que rola só vale pela linha).</summary>
    private static List<string> TextosForaDasCaixas(Visual raiz, Visual referencia)
    {
        var falhas = new List<string>();
        foreach (var t in raiz.GetVisualDescendants().OfType<TextBlock>())
        {
            if (!t.IsEffectivelyVisible || string.IsNullOrWhiteSpace(t.Text) || t.TranslatePoint(default, referencia) is not { } topo)
                continue;
            var r = new Rect(topo, t.Bounds.Size);
            // O próprio texto tem que caber onde foi posto: sem quebra não passa da largura, e com quebra não passa da altura.
            if (t.TextTrimming == TextTrimming.None && t.Inlines is not { Count: > 0 })
            {
                var ft = new FormattedText(t.Text!, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, null);
                if (t.TextWrapping == TextWrapping.NoWrap ? ft.Width > t.Bounds.Width + 1.5 : (ft.MaxTextWidth = Math.Max(1, t.Bounds.Width)) > 0 && ft.Height > t.Bounds.Height + 2)
                    falhas.Add($"\"{t.Text![..Math.Min(30, t.Text.Length)]}\" cortado no próprio texto ({ft.Width:0}x{ft.Height:0} em {t.Bounds.Width:0}x{t.Bounds.Height:0})");
            }
            foreach (var a in t.GetVisualAncestors())
            {
                if (a is ScrollViewer)
                    break;
                if (a is Border b && (b.Classes.Contains("orow") || b.Classes.Contains("rcard")) && b.TranslatePoint(default, referencia) is { } t2)
                {
                    var c = new Rect(t2, b.Bounds.Size);
                    if (r.Bottom > c.Bottom + 1 || r.Right > c.Right + 1 || r.Y < c.Y - 1 || r.X < c.X - 1)
                        falhas.Add($"\"{t.Text![..Math.Min(30, t.Text.Length)]}\" sai da caixa ({r.Y:0}..{r.Bottom:0} em {c.Y:0}..{c.Bottom:0})");
                }
            }
        }
        return falhas;
    }

    // A queixa do dono: as frases dos ajustes do modo jogo (duas a três linhas) passavam da linha e se misturavam com a de
    // baixo. A linha tem que crescer com o texto, em janela larga e estreita e com a letra maior.
    [Fact]
    public Task Otimizacao_TextoMaior_LinhasCrescemENadaVazaDaCaixa() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        foreach (var (w, h, escala) in new[] { (1920, 1040, 1.0), (1366, 768, 1.0), (1366, 768, 1.25), (1000, 700, 1.0), (1000, 700, 1.25), (1366, 768, 1.5) })
        {
            using var mundo = new Mundo();
            var vm = mundo.Vm;
            Bombear(() => vm.Apps.Count == FakeApps.Abertos.Length && !vm.IsBusy);
            var (janela, view) = Shell(vm, w, h, mundo.Temp);
            var nome = $"{w}x{h} letra {escala}";
            try
            {
                AumentarLetra(view, escala);
                Assentar(janela);

                var raiz = view.FindControl<Grid>("Root")!;
                var falhas = TextosForaDasCaixas(view, raiz);
                Assert.True(falhas.Count == 0, $"{nome}: {falhas.Count} texto(s) vazando:\n" + string.Join("\n", falhas.Take(10)));

                // A página tem pelo menos a altura que o texto pede; se a janela é baixa, ela rola em vez de cortar.
                Assert.True(raiz.Bounds.Height >= view.AlturaPedida - 1, $"{nome}: página com {raiz.Bounds.Height} e o texto pede {view.AlturaPedida}");
                var scroll = view.FindControl<ScrollViewer>("Scroll")!;
                Assert.True(scroll.Extent.Height >= raiz.Bounds.Height - 1, $"{nome}: a rolagem não alcança a página toda");

                // Cada linha dos ajustes é do tamanho do texto dela ou maior, e uma não invade a seguinte.
                var linhas = view.FindControl<ItemsControl>("Ajustes")!.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("orow")).ToList();
                Assert.Equal(5, linhas.Count);
                for (var i = 0; i < linhas.Count; i++)
                {
                    var texto = linhas[i].GetVisualDescendants().OfType<StackPanel>().First(p => p.Children.OfType<TextBlock>().Count() == 2);
                    Assert.True(linhas[i].Bounds.Height >= texto.Bounds.Height + linhas[i].Padding.Top + linhas[i].Padding.Bottom - 1,
                        $"{nome}: linha {i} com {linhas[i].Bounds.Height} para um texto de {texto.Bounds.Height}");
                    if (i > 0)
                        Assert.True(Baixo(linhas[i - 1], raiz) <= linhas[i].TranslatePoint(default, raiz)!.Value.Y + linhas[i - 1].Margin.Bottom + 1,
                            $"{nome}: linha {i - 1} invade a {i}");
                }

                // As listas que rolam não somem: a altura mínima delas é garantida mesmo com letra grande.
                foreach (var lista in new[] { view.FindControl<ScrollViewer>("ListaApps")!, view.FindControl<ScrollViewer>("ListaInicio")! })
                    Assert.True(lista.Viewport.Height >= 100, $"{nome}: lista com só {lista.Viewport.Height} de altura");

                if (escala > 1)
                {
                    var (bmp, _) = MachineArtTests.Renderizar(janela, w, h);
                    MachineArtTests.Salvar(bmp, $"ferramentas-otimizacao-{w}-letra{escala * 100:0}");
                    bmp.Dispose();
                }
            }
            finally
            {
                janela.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Otimizacao_BotoesChamamOsFalsos_ENadaTocaNoPc() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = new Mundo();
        var vm = mundo.Vm;
        Bombear(() => vm.Apps.Count == FakeApps.Abertos.Length && !vm.IsBusy);
        var (janela, view) = Shell(vm, 1920, 1040, mundo.Temp);

        // Os cinco quadros trazem tudo o que a tela antiga tinha: ajustes, programas, protegidos, HAGS, memória e inicialização.
        Assert.Equal(5, view.GetVisualDescendants().OfType<ToggleSwitch>().Count(t => t.Classes.Contains("rtoggle") && t.DataContext is TweakRow));
        Assert.Equal(FakeApps.Abertos.Length, view.GetVisualDescendants().OfType<CheckBox>().Count());
        Assert.Equal(5, vm.Kept.Count);
        Assert.Equal(7, view.GetVisualDescendants().OfType<ToggleSwitch>().Count(t => t.DataContext is StartupRow));
        Assert.Equal("OBS, Discord, Spotify: Sua live e o áudio dela", vm.Kept[0].Chip);
        // Os sugeridos já vêm marcados e o ajuste que não é padrão vem desligado.
        Assert.Equal(6, vm.Apps.Count(a => a.IsChecked));
        Assert.False(vm.Tweaks.Single(t => t.Tweak.Id == "mouse").IsChecked);

        // Estado desligado.
        Assert.Equal("Modo jogo desligado", vm.BigTitle);
        Assert.DoesNotContain("rdanger", Botao(view, "Ligar modo jogo").Classes);

        // Ligar: o botão chama a sessão, que aplica os ajustes marcados e fecha os programas marcados (tudo falso).
        Clicar(Botao(view, "Ligar modo jogo"));
        Bombear(() => vm.IsOn && !vm.IsBusy);
        Assert.Equal(["ajuste:energia", "ajuste:jogo", "ajuste:xbox", "ajuste:fso", "fecha:OneDrive", "fecha:Teams", "fecha:Widgets", "fecha:YourPhone",
            "fecha:Cortana", "fecha:Edge"], mundo.Log);
        Assert.Equal("Modo jogo ligado", vm.BigTitle);
        Assert.Contains("4 ajustes aplicados e 6 programas fechados", vm.BigText);
        Assert.Contains("Tudo volta ao normal", vm.BigText);
        janela.UpdateLayout();
        // Ligado: as chaves e as listas ficam travadas, o botão vira Desligar.
        Assert.False(view.FindControl<ItemsControl>("Ajustes")!.IsEffectivelyEnabled);
        var (bmp, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
        MachineArtTests.Salvar(bmp, "ferramentas-otimizacao-1920-ligado");
        bmp.Dispose();

        // O botão redondo desliga e volta tudo (de trás para frente), reabrindo os programas.
        mundo.Log.Clear();
        var redondo = view.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("power"));
        Clicar(redondo);
        Bombear(() => !vm.IsOn && !vm.IsBusy);
        Assert.Equal("volta:fso", mundo.Log[0]);
        Assert.Contains("reabre:OneDrive", mundo.Log);
        Assert.Equal("Modo jogo desligado", vm.BigTitle);

        // E o botão grande liga de novo e o Desligar e voltar ao normal desfaz.
        Clicar(Botao(view, "Ligar modo jogo"));
        Bombear(() => vm.IsOn && !vm.IsBusy);
        mundo.Log.Clear();
        Clicar(Botao(view, "Desligar e voltar ao normal"));
        Bombear(() => !vm.IsOn && !vm.IsBusy);
        Assert.Contains("volta:energia", mundo.Log);

        // Liberar memória chama só o falso (a barra lê de novo depois).
        Assert.Equal(0, mundo.Liberacoes);
        Clicar(Botao(view, "Liberar agora"));
        Bombear(() => mundo.Liberacoes == 1 && !vm.IsBusy);
        Assert.NotNull(vm.PurgeText);

        // HAGS: só a chave de teste muda; o original é anotado e Voltar ao original desfaz.
        const string caminho = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        int? Valor() => mundo.Hags.OpenSubKey(caminho)?.GetValue("HwSchMode") as int?;
        Assert.Null(Valor());
        Assert.False(Botao(view, "Voltar ao original").IsEffectivelyEnabled);
        Clicar(Botao(view, "Ligar"));
        Assert.Equal(2, Valor());
        Assert.True(vm.HagsIsOn);
        Assert.Equal("Ligado no registro", vm.HagsState);
        Clicar(Botao(view, "Desligar"));
        Assert.Equal(1, Valor());
        Assert.True(Botao(view, "Voltar ao original").IsEffectivelyEnabled);
        Clicar(Botao(view, "Voltar ao original"));
        Assert.Null(Valor());
        Assert.Contains("Reinicie o PC", vm.HagsMessage);

        // Programas da inicialização: a chave desliga o item na chave de teste (a entrada continua lá).
        var steam = vm.Startup.Single(r => r.Name == "Steam");
        Assert.True(steam.Enabled);
        steam.Enabled = false;
        Assert.Equal("6 de 7 abrem sozinhos", vm.StartupSummary);
        // Ler a lista de novo do registro de teste mostra o Steam desligado (a entrada continua lá, só a marca mudou).
        Clicar(view.GetVisualDescendants().OfType<Button>().Single(b => b.Command == vm.RefreshStartupCommand));
        Assert.False(vm.Startup.Single(r => r.Name == "Steam").Enabled);

        // Atualizar a lista de programas chama a sessão de novo e o botão do quadro existe.
        mundo.Log.Clear();
        Clicar(view.GetVisualDescendants().OfType<Button>().Single(b => b.Command == vm.RefreshAppsCommand));
        Bombear(() => !vm.IsBusy);
        Assert.Equal(FakeApps.Abertos.Length, vm.Apps.Count);

        // Nada disso aconteceu de verdade no PC: só o falso e a chave de teste.
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Otimizacao_TrocaDeTema_RepintaBarraECaixaDeMarcar() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = new Mundo();
        var vm = mundo.Vm;
        Bombear(() => vm.Apps.Count == FakeApps.Abertos.Length && !vm.IsBusy);
        var (janela, view) = Shell(vm, 1920, 1040, mundo.Temp);
        var app = Application.Current!;
        Color Cor(string chave) => ((ISolidColorBrush)app.FindResource(chave)!).Color;
        CheckBox Marcada() => view.GetVisualDescendants().OfType<CheckBox>().First(c => c.IsChecked == true);
        CheckBox Desmarcada() => view.GetVisualDescendants().OfType<CheckBox>().First(c => c.IsChecked != true);
        Border Quadrado(CheckBox c) => c.GetVisualDescendants().OfType<Border>().First(b => b.Name == "NormalRectangle");
        Color Barra() => ((ISolidColorBrush)view.FindControl<ProgressBar>("BarraUso")!.Foreground!).Color;
        void Conferir()
        {
            // Marcada: fundo e contorno no acento, visto (a parte CheckGlyph do Fluent) na cor do fundo da tela.
            Assert.Equal(Cor("Afs.AccentA"), ((ISolidColorBrush)Quadrado(Marcada()).Background!).Color);
            Assert.Equal(Cor("Afs.AccentA"), ((ISolidColorBrush)Quadrado(Marcada()).BorderBrush!).Color);
            var visto = Marcada().GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single(p => p.Name == "CheckGlyph");
            Assert.Equal(Cor("Afs.Bg"), ((ISolidColorBrush)visto.Stroke!).Color);
            // Desmarcada: contorno apagado, também desligada.
            var vazia = Desmarcada();
            Assert.Equal(Cor("Afs.Muted"), ((ISolidColorBrush)Quadrado(vazia).BorderBrush!).Color);
            vazia.IsEnabled = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Cor("Afs.Muted"), ((ISolidColorBrush)Quadrado(vazia).BorderBrush!).Color);
            vazia.IsEnabled = true;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Cor("Afs.Ram"), Barra());
        }

        Conferir();
        var antesAcento = Cor("Afs.AccentA");
        var antesMudo = Cor("Afs.Muted");

        // Troca de ambiente e de modo com a tela aberta: tudo segue o tema novo.
        AfsBench.App.Theme.ThemeManager.Apply("oceano", "claro", systemIsLight: true);
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.True(Cor("Afs.AccentA") != antesAcento || Cor("Afs.Muted") != antesMudo, "o tema novo não mudou as cores do teste");
        Conferir();
        // A parte em espera é a mesma cor da barra, só mais clara (pela opacidade, sem cor fixa).
        Assert.Equal(Cor("Afs.Ram"), ((ISolidColorBrush)view.FindControl<ProgressBar>("BarraEspera")!.Foreground!).Color);
        Assert.Equal(0.4, view.FindControl<ProgressBar>("BarraEspera")!.Opacity, 3);

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);
}
