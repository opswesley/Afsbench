using System.Globalization;
using AfsBench.App.Controls;
using AfsBench.App.Theme;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Hardware;
using AfsBench.Core.Settings;
using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using AfsBench.Windows.Inventory;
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

namespace AfsBench.App.Tests;

/// <summary>
/// Conferência final do visual novo: abre toda tela e aba do dock dentro do programa (ShellView) em 1920x1040, 1600x900 e
/// 1366x768, nos 5 ambientes de cor, claro e escuro, com dados falsos. Falha se faltar uma chave de recurso, se um texto
/// ficar cortado sem reticências nem dica, ou se um controle sair da área onde está sem rolagem. Com AFSBENCH_SAVEART=1
/// salva os PNGs em art/final/. Também abre tudo sem nenhuma leitura de sensor (PC sem PawnIO ou sem administrador).
/// </summary>
[Collection("Headless")]
public sealed partial class ConferenciaFinalTests
{
    private static readonly string[] Originais = ["noite", "cobre", "vidro", "papel", "blocos"];

    private static readonly (int W, int H)[] Tamanhos = [(1920, 1040), (1600, 900), (1366, 768)];

    // Abas que entram no PNG de amostra das outras combinações de ambiente e modo (em 1600x900).
    private static readonly string[] Amostra = ["Início", "Peças", "Agora", "Otimização", "Resultados"];

    private sealed class Mundo : IDisposable
    {
        public readonly TempPaths Temp = new();
        public readonly List<IDisposable> Outros = [];
        public HardwareViewModel Hw = null!;
        public SensorsViewModel Sensores = null!;
        public GpuViewModel Gpu = null!;
        public OverviewViewModel Inicio = null!;
        public TestsViewModel Testes = null!;
        public MemoryViewModel Memoria = null!;
        public GamesViewModel? Jogos;
        public BenchmarksViewModel Bench = null!;
        public CompareViewModel Resultados = null!;
        public OptimizationViewModel Otimizacao = null!;
        public NetworkViewModel Rede = null!;
        public BatteryViewModel Bateria = null!;
        public AppsViewModel Programas = null!;
        public LibraryViewModel Biblioteca = null!;
        public EstimateViewModel Estimativa = null!;
        public DriversViewModel Drivers = null!;
        public OcGuideViewModel Oc = null!;

        public void Dispose()
        {
            foreach (var o in Outros) o.Dispose();
            Temp.Dispose();
        }
    }

    private static void Esperar(Task t)
    {
        for (var i = 0; !t.IsCompleted && i < 4000; i++)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
        Dispatcher.UIThread.RunJobs();
        Assert.True(t.IsCompleted, "a tarefa não terminou");
        if (t.IsFaulted) throw t.Exception!.GetBaseException();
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

    /// <summary>Com leituras: o PC do Lucas, como nas telas. Sem leituras (semLeitura): nenhum sensor devolve nada.</summary>
    private static Mundo NovoMundo(bool semLeitura)
    {
        var m = new Mundo();
        var temp = m.Temp;
        var store = new InventoryStore(temp.Paths);
        store.Save(HardwarePartsTests.Inventory());
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(HomeSamples.Now);
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        m.Hw = new HardwareViewModel(new FakeCollector { Next = HardwarePartsTests.Inventory() }, store, NullLogger<HardwareViewModel>.Instance)
        {
            ReadDrives = HardwarePartsTests.Drives,
            Time = time,
        };
        m.Hw.Layout = () => HomeSamples.Layout();
        m.Hw.Chipset = () => "X99";
        Esperar(m.Hw.InitializeAsync());
        Esperar(m.Hw.RefreshDrivesAsync());

        m.Inicio = HomeSamples.Vm(layout: HomeSamples.Layout());
        m.Inicio.Refresh();
        Esperar(m.Inicio.SlowRead);
        if (semLeitura)
        {
            m.Sensores = new SensorsViewModel(a => a());
            var inv = Samples.Inventory();
            m.Gpu = new GpuViewModel(() => inv, _ => new GpuCapabilities("RTX 5060", 8L << 30, "12_2", "DXR 1.1", "Tem"), () => null, a => a());
            m.Testes = new TestsViewModel(new TestRunner(new NullCpuRam(), new FakeGpuLoad(), new NoErrors(), new Microsoft.Extensions.Time.Testing.FakeTimeProvider()),
                new SettingsStore(temp.Paths), () => null, a => a());
            m.Bateria = new BatteryViewModel(() => []);
        }
        else
        {
            m.Inicio.Add(HomeSamples.Snapshot());
            m.Sensores = SensorsViewTests.Vm();
            m.Gpu = GpuViewTests.Vm().Vm;
            m.Testes = TestsViewTests.TesteRodando(temp).Vm;
            m.Bateria = BatteryViewTests.Vm(BatteryViewTests.Cheia());
            m.Jogos = GamesViewTests.Vm(temp);
        }
        m.Memoria = MemoryViewTests.NovoVm((_, _, _) => Task.FromException<MemoryCheckResult>(new InvalidOperationException("não roda no teste")));
        m.Memoria.RefreshSummary();

        m.Bench = BenchmarksViewTests.NovoVm(temp);
        var bundles = new BundleStore(temp.Paths);
        bundles.Save(ResultSamples.Bundle("Memória a 2400", ResultSamples.Antes, false));
        m.Resultados = ResultSamples.Vm(bundles, Path.Combine(temp.Paths.Root, "docs"));
        m.Resultados.Refresh();

        var otim = new OptimizationViewTests.Mundo();
        m.Outros.Add(otim);
        m.Otimizacao = otim.Vm;
        var rede = new NetworkViewTests.Mundo();
        m.Outros.Add(rede);
        m.Rede = rede.Vm;
        m.Programas = new AppsViewTests.Mundo().Vm;
        m.Biblioteca = LibraryViewTests.Vm(out _);
        Esperar(m.Biblioteca.RefreshAsync());
        m.Estimativa = EstimateViewTests.Vm();
        m.Drivers = new DriversViewModel(new DriversViewTests.FakeDrivers());
        m.Oc = OcGuideViewTests.Xeon();
        return m;
    }

    private static ShellView NovoShell(Mundo m, int w, int h, bool admin, Func<SettingsPanelViewModel>? configuracoes = null)
    {
        var shell = new ShellViewModel(() => admin, m.Hw, m.Sensores, null, m.Testes, m.Memoria, m.Jogos, m.Bench, m.Otimizacao, m.Inicio, m.Gpu,
            m.Rede, m.Bateria, m.Programas, m.Biblioteca, m.Resultados, m.Estimativa, m.Drivers, m.Oc) { MakeSettings = configuracoes };
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<HardwareViewModel>((_, _) => new HardwareView()));
        janela.DataTemplates.Add(new FuncDataTemplate<SensorsViewModel>((_, _) => new SensorsView()));
        janela.DataTemplates.Add(new FuncDataTemplate<TestsViewModel>((_, _) => new TestsView()));
        janela.DataTemplates.Add(new FuncDataTemplate<MemoryViewModel>((_, _) => new MemoryView()));
        janela.DataTemplates.Add(new FuncDataTemplate<GamesViewModel>((_, _) => new GamesView()));
        janela.DataTemplates.Add(new FuncDataTemplate<BenchmarksViewModel>((_, _) => new BenchmarksView()));
        janela.DataTemplates.Add(new FuncDataTemplate<OptimizationViewModel>((_, _) => new OptimizationView()));
        janela.DataTemplates.Add(new FuncDataTemplate<OverviewViewModel>((_, _) => new OverviewView()));
        janela.DataTemplates.Add(new FuncDataTemplate<GpuViewModel>((_, _) => new GpuView()));
        janela.DataTemplates.Add(new FuncDataTemplate<NetworkViewModel>((_, _) => new NetworkView()));
        janela.DataTemplates.Add(new FuncDataTemplate<BatteryViewModel>((_, _) => new BatteryView()));
        janela.DataTemplates.Add(new FuncDataTemplate<AppsViewModel>((_, _) => new AppsView()));
        janela.DataTemplates.Add(new FuncDataTemplate<LibraryViewModel>((_, _) => new LibraryView()));
        janela.DataTemplates.Add(new FuncDataTemplate<CompareViewModel>((_, _) => new CompareView()));
        janela.DataTemplates.Add(new FuncDataTemplate<EstimateViewModel>((_, _) => new EstimateView()));
        janela.DataTemplates.Add(new FuncDataTemplate<DriversViewModel>((_, _) => new DriversView()));
        janela.DataTemplates.Add(new FuncDataTemplate<OcGuideViewModel>((_, _) => new OcGuideView()));
        janela.Show();
        Atualizar(janela);
        return janela;
    }

    private static void Atualizar(Window janela)
    {
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
    }

    private static string Slug(string s)
    {
        var d = s.Normalize(System.Text.NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string([.. d.Select(c => char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-')]).Trim('-');
    }

    // Texto sem reticências nem dica que não cabe onde está, ou controle fora do lugar onde mora e sem rolagem.
    private static void Conferir(Window janela, string onde, ISet<string> falhas)
    {
        foreach (var v in janela.GetVisualDescendants().OfType<Control>())
        {
            if (!v.IsEffectivelyVisible || v.Bounds.Width <= 0 || v.Bounds.Height <= 0 || v.Opacity <= 0)
                continue;
            if (v.FindAncestorOfType<Drawer>() is not null || v.FindAncestorOfType<Viewbox>() is not null)
                continue;
            // Texto vazio não desenha nada: não há o que cortar.
            if (v is TextBlock { Inlines.Count: 0 } vazio && string.IsNullOrWhiteSpace(vazio.Text))
                continue;
            if (v is TextBlock tb)
                Texto(tb, onde, falhas);
            if (v is TextBlock or Button or Tile or SparkLine or ToggleSwitch or ComboBox or TextBox)
                Dentro(janela, v, onde, falhas);
        }
    }

    private static void Texto(TextBlock tb, string onde, ISet<string> falhas)
    {
        if (string.IsNullOrWhiteSpace(tb.Text) || tb.Inlines is { Count: > 0 })
            return;
        if (tb.TextTrimming != TextTrimming.None)
            return;
        if (ToolTip.GetTip(tb) is not null || tb.GetVisualAncestors().OfType<Control>().Any(a => ToolTip.GetTip(a) is not null))
            return;
        var ft = new FormattedText(tb.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, null);
        var largura = tb.Bounds.Width - tb.Padding.Left - tb.Padding.Right;
        var altura = tb.Bounds.Height - tb.Padding.Top - tb.Padding.Bottom;
        if (tb.TextWrapping == TextWrapping.NoWrap)
        {
            if (ft.Width > largura + 1.5)
                falhas.Add($"{onde}: texto cortado \"{Resumo(tb.Text)}\" ({ft.Width:0} em {largura:0})");
        }
        else
        {
            ft.MaxTextWidth = Math.Max(1, largura);
            if (tb.MaxLines == 0 && ft.Height > altura * 1.06 + 2)
                falhas.Add($"{onde}: texto quebrado passa da altura \"{Resumo(tb.Text)}\" ({ft.Height:0} em {altura:0})");
        }
    }

    private static string Resumo(string s) => s.Length > 40 ? s[..40] + "..." : s;

    private static void Dentro(Window janela, Control v, string onde, ISet<string> falhas)
    {
        if (v.TranslatePoint(default, janela) is not { } topo)
            return;
        var r = new Rect(topo, v.Bounds.Size);
        const double tol = 1.5;
        foreach (var a in v.GetVisualAncestors().OfType<Control>())
        {
            if (ReferenceEquals(a, janela))
                break;
            if (a is ScrollViewer sv)
            {
                if (sv.TranslatePoint(default, janela) is not { } t2)
                    return;
                var vp = new Rect(t2, sv.Bounds.Size);
                if (sv.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled && (r.X < vp.X - tol || r.Right > vp.Right + tol))
                    falhas.Add($"{onde}: {Nome(v)} passa dos lados da rolagem ({r.X:0}..{r.Right:0} em {vp.X:0}..{vp.Right:0})");
                if (sv.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled && (r.Y < vp.Y - tol || r.Bottom > vp.Bottom + tol))
                    falhas.Add($"{onde}: {Nome(v)} passa de cima ou de baixo ({r.Y:0}..{r.Bottom:0} em {vp.Y:0}..{vp.Bottom:0})");
                return;
            }
            if (a is Avalonia.Controls.Presenters.ScrollContentPresenter)
                continue;
            // Texto que passa da caixa pintada onde mora (quadro, linha de lista, botão) mesmo sem corte: é o texto que "vaza"
            // por cima da linha de baixo, como nos ajustes do modo jogo.
            if (v is TextBlock && !a.ClipToBounds && a is Border { Background: not null } caixa && caixa.TranslatePoint(default, janela) is { } t4)
            {
                var c = new Rect(t4, caixa.Bounds.Size);
                if (r.X < c.X - tol || r.Right > c.Right + tol || r.Y < c.Y - tol || r.Bottom > c.Bottom + tol)
                    falhas.Add($"{onde}: {Nome(v)} vaza da caixa ({r.X:0},{r.Y:0},{r.Right:0},{r.Bottom:0} em {c.X:0},{c.Y:0},{c.Right:0},{c.Bottom:0})");
            }
            if (a.ClipToBounds && a.TranslatePoint(default, janela) is { } t3)
            {
                var c = new Rect(t3, a.Bounds.Size);
                if (r.X < c.X - tol || r.Right > c.Right + tol || r.Y < c.Y - tol || r.Bottom > c.Bottom + tol)
                    falhas.Add($"{onde}: {Nome(v)} sai de {a.GetType().Name} ({r.X:0},{r.Y:0},{r.Right:0},{r.Bottom:0} em {c.X:0},{c.Y:0},{c.Right:0},{c.Bottom:0})");
            }
        }
        var janelaR = new Rect(0, 0, janela.Bounds.Width, janela.Bounds.Height);
        if (r.X < -tol || r.Right > janelaR.Right + tol || r.Y < -tol || r.Bottom > janelaR.Bottom + tol)
            falhas.Add($"{onde}: {Nome(v)} sai da janela ({r.X:0},{r.Y:0},{r.Right:0},{r.Bottom:0})");
    }

    private static string Nome(Control v) => v is TextBlock t ? $"texto \"{Resumo(t.Text ?? "")}\"" : v is ContentControl { Content: string s } ? $"{v.GetType().Name} \"{Resumo(s)}\"" : v.GetType().Name;

    private static void ComRework(Action corpo) => MachineArtTests.ComTemaDeVerdade(() =>
    {
        var app = Application.Current!;
        var icones = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") };
        var fluent = new FluentTheme();
        var rework = new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") };
        app.Resources.MergedDictionaries.Add(icones);
        app.Styles.Add(fluent);
        app.Styles.Add(rework);
        var tinha = app.Resources.ContainsKey("Afs.Font");
        app.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        try { corpo(); }
        finally
        {
            if (!tinha) app.Resources.Remove("Afs.Font");
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    });

    private static void PercorrerTabs(ShellView janela, string ambiente, string modo, int w, int h, bool salvarTudo, bool salvarAmostra,
        ISet<string> falhas, Action<ShellView, NavTab>? extra = null)
    {
        var shell = (ShellViewModel)janela.DataContext!;
        foreach (var area in shell.Areas)
            foreach (var aba in area.Tabs)
            {
                shell.SelectedArea = area;
                shell.SelectedTab = aba;
                Atualizar(janela);
                var onde = $"{w}x{h} {area.Title}/{aba.Title}";
                Conferir(janela, onde, falhas);
                extra?.Invoke(janela, aba);
                if (salvarTudo || (salvarAmostra && Amostra.Contains(aba.Title)))
                {
                    var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
                    Assert.True(pintados > w * h / 2, $"{onde}: só {pintados} pixels pintados");
                    MachineArtTests.Salvar(bmp, $"final/{Slug(area.Title)}-{Slug(aba.Title)}-{w}-{ambiente}-{modo}");
                    bmp.Dispose();
                }
            }
    }

    private static void SemFalhas(SortedSet<string> falhas)
    {
        // Mesma falha em vários ambientes só conta uma vez (o texto não muda com a cor).
        Assert.True(falhas.Count == 0, $"{falhas.Count} problema(s):\n" + string.Join("\n", falhas.Take(400)));
    }

    private sealed class ProtetorFalso : AfsBench.Core.Ai.IKeyProtector
    {
        public string Protect(string plain) => "dpapi:" + plain;
        public string? Unprotect(string stored) => stored.StartsWith("dpapi:", StringComparison.Ordinal) ? stored[6..] : null;
    }

    // Ajustes (a gaveta): as cinco abas desenham sem cortar e cabem na largura da gaveta.
    [Fact]
    public Task Ajustes_AsCincoAbas_Desenham() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = NovoMundo(semLeitura: false);
        var config = new AfsBench.Core.Settings.AppSettings { Ai = new AfsBench.Core.Ai.AiSettings(true, "groq", "", "dpapi:chave") };
        var servico = new AfsBench.Core.Ai.AiService(new AfsBench.Core.Ai.AiClient(new AfsBench.Core.Ai.AiHttp()), () => config, new ProtetorFalso())
        {
            Usage = new AfsBench.Core.Ai.AiUsage(),
        };
        servico.Usage!.Record("groq", new AfsBench.Core.Ai.AiRateInfo(Remaining: 2, Limit: 30));
        var vm = new SettingsPanelViewModel(config, (_, _) => { }, _ => { })
        {
            Ai = new AiSettingsViewModel(() => config, _ => { }, new ProtetorFalso(), servico, _ => { }),
            GetText = (_, _) => Task.FromResult<string?>(null), // só para o bloco "Atualizações" aparecer
            CurrentVersion = new Version(0, 0, 4),
        };
        // Conexão já confirmada nesta execução: a bolinha fica verde sem precisar de internet.
        vm.Ai!.StartAutoCheckAsync(new AiConnectionMemo { Connected = "groq||dpapi:chave" }).GetAwaiter().GetResult();
        var janela = NovoShell(mundo, 1100, 900, admin: true, () => vm);
        janela.DataTemplates.Add(new FuncDataTemplate<SettingsPanelViewModel>((_, _) => new SettingsPanel()));
        try
        {
            ((ShellViewModel)janela.DataContext!).OpenSettingsCommand.Execute(null);
            Atualizar(janela);
            foreach (var aba in new[] { "aparencia", "ia", "testes", "teclas", "geral" })
            {
                vm.ShowTabCommand.Execute(aba);
                Atualizar(janela);
                var (bmp, pintados) = MachineArtTests.Renderizar(janela, 1100, 900);
                Assert.True(pintados > 1100 * 900 / 2, $"aba {aba}: só {pintados} pixels pintados");
                MachineArtTests.Salvar(bmp, $"ajustes/{aba}");
                bmp.Dispose();
            }
        }
        finally { janela.Close(); }
    }), TestContext.Current.CancellationToken);

    // Imagem do README: Modo RAM com a barra de carregando e a análise item por item aberta.
    [Fact]
    public Task Readme_ModoRam_ComBarraEAnaliseItemPorItem() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var mundo = NovoMundo(semLeitura: false);
        var janela = NovoShell(mundo, 1920, 1500, admin: true);
        try
        {
            var shell = (ShellViewModel)janela.DataContext!;
            var area = shell.Areas.First(a => a.Title == "Jogos");
            shell.SelectedArea = area;
            shell.SelectedTab = area.Tabs.First(t => t.Title == "Modo RAM");
            Atualizar(janela);
            var ram = mundo.Jogos!.RamMode!;
            Esperar(ram.RefreshPreviewCommand.ExecuteAsync(null));
            Atualizar(janela);
            janela.GetVisualDescendants().OfType<RamModeView>().First().FindControl<Expander>("DetailExpander")!.IsExpanded = true;
            typeof(RamModeViewModel).GetProperty("ProgressText")!.GetSetMethod(true)!.Invoke(ram, ["Fechando programas (3 de 8): chrome"]);
            Atualizar(janela);
            var (bmp, pintados) = MachineArtTests.Renderizar(janela, 1920, 1500);
            Assert.True(pintados > 1920 * 1500 / 2);
            MachineArtTests.Salvar(bmp, "readme/modo-ram-analise");
            bmp.Dispose();
        }
        finally { janela.Close(); }
    }), TestContext.Current.CancellationToken);

    // Tela "Carregando" da abertura: desenha por cima de tudo, com a barra e a etapa que falta.
    [Fact]
    public Task Abertura_TelaDeCarregamento_Desenha() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        ThemeManager.Apply(Environment.GetEnvironmentVariable("AFSBENCH_README") == "1" ? "papel" : "noite", "escuro", systemIsLight: false);
        if (Environment.GetEnvironmentVariable("AFSBENCH_README") == "1")
            AfsBench.App.Theme.SkinManager.Apply("vidro");
        using var mundo = NovoMundo(semLeitura: false);
        var janela = NovoShell(mundo, 1366, 768, admin: true);
        try
        {
            var shell = (ShellViewModel)janela.DataContext!;
            shell.BeginLoading([("sensores", "Abrindo os sensores do PC (leva alguns segundos)...", 60), ("pecas", "Lendo as peças do PC...", 40)]);
            janela.Show();
            Dispatcher.UIThread.RunJobs();
            var (bmp, pintados) = MachineArtTests.Renderizar(janela, 1366, 768);
            Assert.True(pintados > 1366 * 768 / 2);
            MachineArtTests.Salvar(bmp, "final/abertura-carregando-1366-noite-escuro");
            bmp.Dispose();
            Assert.True(janela.FindControl<Border>("Loading")!.IsVisible);
        }
        finally
        {
            janela.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Telas_TodasConferidas_NosAmbientes_ClaroEEscuro() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        var app = Application.Current!;
        using var mundo = NovoMundo(semLeitura: false);
        var chaves = ResourceTests.ChavesDoTemaUsadas();
        var falhas = new SortedSet<string>(StringComparer.Ordinal);
        var vistas = new HashSet<string>();
        foreach (var (id, _) in Ambientes.All)
            foreach (var modo in new[] { "escuro", "claro" })
            {
                ThemeManager.Apply(id == "noite" && Environment.GetEnvironmentVariable("AFSBENCH_README") == "1" ? "papel" : id, modo, systemIsLight: false);
                foreach (var chave in chaves)
                    Assert.True(app.TryGetResource(chave, app.ActualThemeVariant, out _), $"{id}/{modo}: {chave} não existe no Application");
                var principal = id == "noite" && modo == "escuro";
                // Os cinco do modelo passam pelos três tamanhos; os novos (só mudam a cor) por um, para o teste não ficar enorme.
                foreach (var (w, h) in Tamanhos.Where(t => Originais.Contains(id) || t.W == 1600))
                {
                    var janela = NovoShell(mundo, w, h, admin: true);
                    try
                    {
                        var achadas = new HashSet<string>();
                        PercorrerTabs(janela, id, modo, w, h,
                            salvarTudo: principal && w != 1600, salvarAmostra: !principal && w == 1600, achadas);
                        // O texto não muda com a cor: só o primeiro ambiente conta a falha, com o nome dele.
                        foreach (var f in achadas)
                            if (vistas.Add(f))
                                falhas.Add($"[{id}/{modo}] {f}");
                    }
                    finally
                    {
                        janela.Close();
                        Dispatcher.UIThread.RunJobs();
                    }
                }
            }
        SemFalhas(falhas);
    }), TestContext.Current.CancellationToken);

    // Letra maior (como a configuração de texto grande do Windows): o texto cresce e a janela não. Nenhuma tela pode cortar
    // palavra nem deixar texto vazar da caixa dele; onde falta lugar, a caixa cresce ou a página rola.
    [Fact]
    public Task Telas_ComLetraMaior_NadaCortadoNemVazando() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        ThemeManager.Apply("noite", "claro", systemIsLight: false);
        using var mundo = NovoMundo(semLeitura: false);
        var falhas = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (w, h, escala) in new[] { (1366, 768, 1.25), (1000, 700, 1.0) })
        {
            var janela = NovoShell(mundo, w, h, admin: true);
            try
            {
                var shell = (ShellViewModel)janela.DataContext!;
                var ja = new HashSet<TextBlock>();
                foreach (var area in shell.Areas)
                    foreach (var aba in area.Tabs)
                    {
                        shell.SelectedArea = area;
                        shell.SelectedTab = aba;
                        Atualizar(janela);
                        if (escala > 1)
                        {
                            foreach (var t in janela.GetVisualDescendants().OfType<TextBlock>())
                                if (ja.Add(t))
                                {
                                    t.FontSize *= escala;
                                    // Altura de linha fixa também cresce com a letra (senão as linhas se pisam).
                                    if (!double.IsNaN(t.LineHeight))
                                        t.LineHeight *= escala;
                                }
                            Atualizar(janela);
                        }
                        // Fora da conferência por enquanto: o controle de posição do overlay (outra frente de trabalho) e as linhas de
                        // teste do Benchmarks na largura mínima, que têm colunas fixas demais e pedem um desenho próprio para 1000.
                        if (aba.Title == "Overlay" || (w == 1000 && aba.Title == "Benchmarks"))
                            continue;
                        var achadas = new HashSet<string>();
                        Conferir(janela, $"{w}x{h} letra {escala} {area.Title}/{aba.Title}", achadas);
                        foreach (var f in achadas)
                            falhas.Add(f);
                        if (achadas.Count > 0)
                        {
                            var (bmp, _) = MachineArtTests.Renderizar(janela, w, h);
                            MachineArtTests.Salvar(bmp, $"letra/{Slug(area.Title)}-{Slug(aba.Title)}-{w}-letra{escala * 100:0}");
                            bmp.Dispose();
                        }
                    }
            }
            finally
            {
                janela.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
        SemFalhas(falhas);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Telas_SemNenhumaLeitura_TodasAbremEMostramSemLeitura() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        ThemeManager.Apply(Environment.GetEnvironmentVariable("AFSBENCH_README") == "1" ? "papel" : "noite", "escuro", systemIsLight: false);
        if (Environment.GetEnvironmentVariable("AFSBENCH_README") == "1")
            AfsBench.App.Theme.SkinManager.Apply("vidro");
        using var mundo = NovoMundo(semLeitura: true);
        var falhas = new SortedSet<string>(StringComparer.Ordinal);
        var comSemLeitura = new HashSet<string>();
        // Sem administrador: o aviso do topo aparece junto, e a página tem menos altura.
        foreach (var (w, h) in new[] { (1920, 1040), (1366, 768) })
        {
            var janela = NovoShell(mundo, w, h, admin: false);
            try
            {
                var shell = (ShellViewModel)janela.DataContext!;
                Assert.True(shell.ShowAdminWarning);
                PercorrerTabs(janela, "noite", "escuro", w, h, salvarTudo: false, salvarAmostra: false, falhas, (j, aba) =>
                {
                    var textos = j.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "");
                    if (textos.Any(t => t.Contains("sem leitura", StringComparison.OrdinalIgnoreCase)))
                        comSemLeitura.Add(aba.Title);
                });
            }
            finally
            {
                janela.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
        // As telas que vivem de sensor mostram "sem leitura" em vez de número, sem travar.
        foreach (var aba in new[] { "Início", "Sensores", "Placa de vídeo" })
            Assert.True(comSemLeitura.Contains(aba), $"{aba}: não mostrou \"sem leitura\"");
        SemFalhas(falhas);
    }), TestContext.Current.CancellationToken);

    // Campos de texto sem fundo próprio: pegam o pincel Afs.Field do estilo global do Rework, nos dois modos e ao trocar o tema ao vivo.
    [Fact]
    public Task CamposDeTexto_UsamOFundoDoVisualNovo_NosDoisModosEAoTrocarAoVivo() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        var app = Application.Current!;
        using var mundo = NovoMundo(semLeitura: false);
        var abas = new[] { "Resultados", "Rede", "Benchmarks", "Biblioteca" };
        var minimo = new Dictionary<string, int> { ["Resultados"] = 1, ["Rede"] = 4, ["Benchmarks"] = 0, ["Biblioteca"] = 2 };
        foreach (var inicio in new[] { "escuro", "claro" })
        {
            ThemeManager.Apply("noite", inicio, systemIsLight: false);
            var janela = NovoShell(mundo, 1920, 1040, admin: true);
            try
            {
                mundo.Biblioteca.Drop([@"C:\Jogos\Novo Jogo\novo.exe"]);
                var shell = (ShellViewModel)janela.DataContext!;
                foreach (var nome in abas)
                {
                    var area = shell.Areas.First(a => a.Tabs.Any(t => t.Title == nome));
                    shell.SelectedArea = area;
                    shell.SelectedTab = area.Tabs.First(t => t.Title == nome);
                    Atualizar(janela);
                    if (nome == "Biblioteca")
                    {
                        mundo.Biblioteca.EditProfileCommand.Execute(mundo.Biblioteca.Games.First(g => g.Name == "Counter-Strike 2"));
                        Atualizar(janela);
                    }
                    foreach (var modo in new[] { inicio, inicio == "escuro" ? "claro" : "escuro" })
                    {
                        // A segunda volta troca o tema com a tela aberta.
                        ThemeManager.Apply("noite", modo, systemIsLight: false);
                        Atualizar(janela);
                        var campo = (SolidColorBrush)app.FindResource("Afs.Field")!;
                        var seus = janela.GetVisualDescendants().OfType<TextBox>()
                            .Where(t => t.IsEffectivelyVisible && t.Bounds.Width > 0 && t.FindAncestorOfType<AutoCompleteBox>() is null && t.Background is ISolidColorBrush { Color.A: > 0 }).ToList();
                        Assert.True(seus.Count >= minimo[nome], $"{nome}/{modo}: só {seus.Count} campo(s) com o fundo do estilo");
                        foreach (var t in seus)
                            Assert.True(ReferenceEquals(t.Background, campo), $"{nome}/{modo} (começou {inicio}): campo \"{t.PlaceholderText}\" sem o pincel Afs.Field");
                        if (inicio == modo)
                        {
                            var (bmp, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
                            MachineArtTests.Salvar(bmp, $"campos/{Slug(nome)}-1920-noite-{modo}");
                            bmp.Dispose();
                        }
                    }
                    ThemeManager.Apply("noite", inicio, systemIsLight: false);
                }
            }
            finally
            {
                janela.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }), TestContext.Current.CancellationToken);
}
