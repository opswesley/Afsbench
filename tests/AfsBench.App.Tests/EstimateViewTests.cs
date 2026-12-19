using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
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

namespace AfsBench.App.Tests;

/// <summary>Jogos > FPS esperado: o modelo (capas e tabela, Hz do monitor, banco) e a tela dentro do programa.</summary>
[Collection("Headless")]
public sealed class EstimateViewTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);

    // O PC do Lucas: Ryzen 7 5700X, RTX 5060 8 GB e o AOC 24G2 a 60 de 75 Hz (DisplayPort).
    private static HardwareInventory Inv() => BenchSamples.Inventory() with
    {
        Gpus = [new GpuInfo("NVIDIA GeForce RTX 5060", null, 8L << 30, "32.0.15.8157", null)],
        Monitors = [new MonitorInfo("AOC", "24G2", null, 1920, 1080, 60, 75, null)],
    };

    private static GameSessionRecord Partida(string nome, double fps, double baixo) => new(Guid.NewGuid().ToString("N"),
        new GameInfo(nome.ToLowerInvariant() + ".exe", nome, 1920, 1080, 75), "NVIDIA GeForce RTX 5060", "Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz",
        T0, T0.AddMinutes(40), new FpsSummary(30, fps, fps * 1.4, baixo, baixo * 0.8, TimeSpan.FromMinutes(40), TimeSpan.Zero), []);

    private static readonly GameSessionRecord[] Jogadas =
    [
        Partida("Counter-Strike 2", 284, 158), Partida("Valorant", 388, 241), Partida("Fortnite", 137, 95),
        Partida("Apex Legends", 163, 104), Partida("Hollow Knight", 240, 200),
    ];

    private static MachineLayout Layout(params MonitorLink[] monitores) => new() { Monitors = monitores };

    private static Avalonia.Media.Imaging.WriteableBitmap Capa(Color cor)
    {
        var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(90, 135), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using var fb = bmp.Lock();
        var linha = new byte[fb.RowBytes];
        for (var y = 0; y < 135; y++)
        {
            for (var x = 0; x < 90; x++)
            {
                var f = y / 135.0;
                linha[x * 4] = (byte)(cor.B * (1 - f) + 30 * f);
                linha[x * 4 + 1] = (byte)(cor.G * (1 - f) + 20 * f);
                linha[x * 4 + 2] = (byte)(cor.R * (1 - f) + 40 * f);
                linha[x * 4 + 3] = 255;
            }
            System.Runtime.InteropServices.Marshal.Copy(linha, 0, fb.Address + y * fb.RowBytes, fb.RowBytes);
        }
        return bmp;
    }

    internal static EstimateViewModel Vm(MachineLayout? layout = null, Action<string>? salvar = null, Func<string>? ler = null, bool comArte = false,
        bool semMonitor = false)
    {
        var cores = new[] { "#c07a2a", "#2a5bd0", "#d0402a", "#2a9d6b", "#8b3fd9", "#4a6cf7" };
        var inv = semMonitor ? Inv() with { Monitors = [] } : Inv();
        var vm = new EstimateViewModel(() => inv, () => [], () => [.. Jogadas])
        {
            Layout = () => layout,
            SaveView = salvar,
            LoadView = ler,
            // A metade dos jogos tem capa, uns têm só o ícone e o resto fica com a letra grande.
            // Para as imagens do README: AFSBENCH_REALCOVERS=1 usa as capas de verdade do cache local do AfsBench.
            LoadArt = Environment.GetEnvironmentVariable("AFSBENCH_REALCOVERS") == "1"
                ? name =>
                {
                    var arquivo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AfsBench", "capas",
                        Path.ChangeExtension(AfsBench.Core.Games.GameCovers.FileName(name), ".jpg"));
                    // Capas que o cache não tem (AFSBENCH_EXTRACOVERS aponta uma pasta fora do repositório).
                    if (!File.Exists(arquivo) && Environment.GetEnvironmentVariable("AFSBENCH_EXTRACOVERS") is { } extra)
                        arquivo = Path.Combine(extra, Path.GetFileName(arquivo));
                    return File.Exists(arquivo) ? new GameArtImage(new Avalonia.Media.Imaging.Bitmap(arquivo), true) : null;
                }
                : comArte
                ? name => (Math.Abs(name.GetHashCode()) % 4) switch
                {
                    0 or 1 => new GameArtImage(Capa(Color.Parse(cores[Math.Abs(name.GetHashCode()) % cores.Length])), true),
                    2 => new GameArtImage(Capa(Color.Parse("#ff4655")), false),
                    _ => null,
                }
                : null,
        };
        vm.Refresh();
        return vm;
    }

    [Fact]
    public void View_PadraoCapas_ETrocaETrocaDeVolta()
    {
        var guardados = new List<string>();
        var vm = Vm(salvar: guardados.Add);
        Assert.Equal("capas", vm.View);
        Assert.True(vm.IsCovers);
        Assert.False(vm.IsTable);
        Assert.Equal("Capas", vm.ViewLabel);
        Assert.Equal(["Capas", "Tabela"], vm.ViewOptions);

        // Os botões do alto trocam pela etiqueta; a escolha vai para as configurações.
        vm.ViewLabel = "Tabela";
        Assert.Equal("tabela", vm.View);
        Assert.True(vm.IsTable);
        Assert.False(vm.IsCovers);
        vm.ViewLabel = "Capas";
        Assert.Equal("capas", vm.View);
        Assert.True(vm.IsCovers);
        // Escolher o que já está escolhido não grava de novo.
        vm.View = "capas";
        Assert.Equal(["tabela", "capas"], guardados);

        // Valor estranho vira capas.
        vm.View = "tabela";
        vm.View = "grade";
        Assert.Equal("capas", vm.View);
    }

    [Fact]
    public void View_VemDasConfiguracoes_NaCriacao()
    {
        Assert.Equal("tabela", Vm(ler: () => "tabela").View);
        Assert.Equal("capas", Vm(ler: () => "capas").View);
        Assert.Equal("capas", Vm(ler: () => "qualquer coisa").View);
        // Ler as configurações não conta como uma troca: nada é gravado de volta.
        var guardados = new List<string>();
        Vm(salvar: guardados.Add, ler: () => "tabela");
        Assert.Empty(guardados);
    }

    [Fact]
    public void MonitorHz_SemLeitura_ENaoInventaSessenta()
    {
        var vm = Vm(layout: null, semMonitor: true);
        Assert.Null(vm.MonitorHz);
        Assert.Equal("FPS médio", vm.BarHeader);
    }

    [Fact]
    public void MonitorHz_VemDoMonitorPrincipal_ESegueOLayout()
    {
        var principal = new MonitorLink("AOC 24G2", "DisplayPort", 60, 75, false);
        var segundo = new MonitorLink("TV", "HDMI", 60, 144, false);
        var layout = Layout(principal, segundo);
        var vm = Vm(layout: layout);
        // O primeiro monitor é o principal; o risco marca o máximo dele.
        Assert.Equal(75, vm.MonitorHz);
        Assert.Equal("FPS médio (o risco é o 75 Hz do seu monitor)", vm.BarHeader);

        // Sem máximo conhecido, vale o de agora; mudou o layout, o risco acompanha.
        layout = Layout(new MonitorLink("AOC 24G2", "DisplayPort", 60, null, false));
        var vm2 = new EstimateViewModel(() => Inv() with { Monitors = [new MonitorInfo("AOC", "24G2", null, 1920, 1080, 60, 0, null)] }, () => [], () => [])
        {
            Layout = () => layout,
        };
        vm2.Refresh();
        Assert.Equal(60, vm2.MonitorHz);
        layout = Layout(new MonitorLink("AOC 24G2", "DisplayPort", 144, 144, false));
        vm2.RefreshMonitor();
        Assert.Equal(144, vm2.MonitorHz);
    }

    [Fact]
    public Task RefreshArt_CapasQueChegamDepoisDaBiblioteca_EntramSemMexerNaBusca() => TileTests.Sessao.Dispatch(() =>
    {
        GameArtImage? arte = null;
        var vm = new EstimateViewModel(() => Inv(), () => [], () => [.. Jogadas]) { LoadArt = _ => arte };
        vm.Refresh();
        Assert.All(vm.Rows, r => Assert.True(r.NoArt));
        vm.Search = "counter";

        arte = new GameArtImage(Capa(Color.Parse("#2a5bd0")), true);
        vm.RefreshArt();
        Assert.All(vm.Rows, r => Assert.True(r.HasCover));
        Assert.Equal(["Counter-Strike 2"], vm.Shown.Select(r => r.Name));
        Assert.True(vm.Shown[0].HasCover);
        Assert.Equal("284", vm.Shown[0].Fps);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public void FpsBar_RiscoSoComHz()
    {
        Assert.Null(new FpsBar { Value = 100, Max = 240 }.MarkPosition);
        Assert.Equal(75.0 / 240, new FpsBar { Value = 100, Max = 240, Hz = 75 }.MarkPosition!.Value, 6);
        // O risco nunca sai da barra.
        Assert.Equal(1.0, new FpsBar { Value = 100, Max = 60, Hz = 75 }.MarkPosition!.Value, 6);
    }

    [Fact]
    public void Jogos_OrdemDoMaisParaOMenos_ComEtiquetaDeOrigem()
    {
        var vm = Vm();
        Assert.True(vm.Rows.Count >= 30);
        Assert.Equal(vm.Rows.Count, vm.Shown.Count);
        Assert.Equal(vm.Rows.OrderByDescending(r => r.AvgValue).Select(r => r.Name), vm.Rows.Select(r => r.Name));
        var cs = vm.Rows.Single(r => r.Name == "Counter-Strike 2");
        Assert.True(cs.IsMeasured);
        Assert.Equal("medido", cs.SourceTag);
        Assert.Equal("284", cs.Fps);
        Assert.StartsWith("1% baixo 158", cs.Detail);
        // Jogo medido que não está na tabela também entra, e os outros são simulados pelo fator ou vêm da tabela.
        Assert.Contains(vm.Rows, r => r.Name == "Hollow Knight" && r.IsMeasured);
        Assert.Contains(vm.Rows, r => r.IsSimulated || r.IsTable);
        Assert.All(vm.Rows, r => Assert.Equal(vm.Rows[0].BarMax, r.BarMax));
    }

    [Fact]
    public void Busca_FiltraPeloNomeOuPeloTipo_ECountTextUsaOPluralCerto()
    {
        var vm = Vm();
        vm.Search = "counter";
        Assert.Equal(["Counter-Strike 2"], vm.Shown.Select(r => r.Name));
        Assert.StartsWith("1 jogo,", vm.CountText);
        Assert.False(vm.NoMatch);

        vm.Search = "zzzz";
        Assert.Empty(vm.Shown);
        Assert.True(vm.NoMatch);
        Assert.StartsWith("0 jogos,", vm.CountText);

        vm.Search = "";
        Assert.Equal(vm.Rows.Count, vm.Shown.Count);
        // A busca ignora as maiúsculas e olha também o tipo do jogo.
        vm.Search = "MOBA";
        Assert.NotEmpty(vm.Shown);
        Assert.All(vm.Shown, r => Assert.Contains("moba", r.Genre.ToLowerInvariant()));
    }

    [Fact]
    public async Task Banco_ExportarEImportar_UsamSoPastasTemporarias()
    {
        using var temp = new TempPaths();
        Directory.CreateDirectory(temp.Paths.Root);
        var arquivo = Path.Combine(temp.Paths.Root, "banco.afsbench");
        var importados = 0;
        var comBanco = new EstimateViewModel(() => Inv(), () => [], () => [.. Jogadas])
        {
            ExportDatabase = () => { File.WriteAllText(arquivo, "{}"); return arquivo; },
            ImportDatabase = () => Task.FromResult<(int, string)?>((importados, "pc-de-teste.afsbench")),
        };
        comBanco.Refresh();

        comBanco.ExportCommand.Execute(null);
        Assert.True(File.Exists(arquivo));
        Assert.StartsWith("Banco salvo em ", comBanco.DbMessage);

        importados = 3;
        await comBanco.ImportCommand.ExecuteAsync(null);
        Assert.Equal("pc-de-teste.afsbench: 3 partida(s) somada(s) ao banco.", comBanco.DbMessage);
        importados = 0;
        await comBanco.ImportCommand.ExecuteAsync(null);
        Assert.Equal("pc-de-teste.afsbench: nenhuma partida nova (já estavam no banco).", comBanco.DbMessage);

        comBanco.DismissDbMessageCommand.Execute(null);
        Assert.Null(comBanco.DbMessage);

        // Cancelar a escolha do arquivo não muda nada; erro de disco vira texto.
        var cancela = new EstimateViewModel(() => Inv(), () => [], () => [])
        {
            ImportDatabase = () => Task.FromResult<(int, string)?>(null),
            ExportDatabase = () => throw new IOException("disco cheio"),
        };
        await cancela.ImportCommand.ExecuteAsync(null);
        Assert.Null(cancela.DbMessage);
        cancela.ExportCommand.Execute(null);
        Assert.Equal("Não deu para salvar: disco cheio", cancela.DbMessage);
    }

    // ---------- tela dentro do programa ----------

    private static (ShellView Janela, EstimateView View, ContentControl Pagina) Shell(EstimateViewModel vm, int w, int h, TempPaths temp)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => true, hw, new SensorsViewModel(a => a()), estimate: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Jogos");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "FPS esperado");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<EstimateViewModel>((_, _) => new EstimateView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<EstimateView>().Single(),
            janela.GetVisualDescendants().OfType<ContentControl>().First(c => c.Content is EstimateViewModel));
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

    private static void Tela(int w, int h, string nome, int colunasEsperadas)
    {
        using var temp = new TempPaths();
        var layout = Layout(new MonitorLink("AOC 24G2", "DisplayPort", 60, 75, false));
        var vm = Vm(layout, comArte: true);
        var (janela, view, pagina) = Shell(vm, w, h, temp);
        var baixoPagina = pagina.TranslatePoint(new Point(0, pagina.Bounds.Height), janela)!.Value.Y;

        // ----- capas (o padrão) -----
        Assert.True(vm.IsCovers);
        var capas = view.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("cv")).ToList();
        Assert.Equal(vm.Shown.Count, capas.Count);
        Assert.Equal(colunasEsperadas, view.Colunas);
        var grade = view.FindControl<ItemsControl>("Capas")!;
        var painel = grade.GetVisualDescendants().OfType<WrapPanel>().First();
        // Sem sobra à direita e capas 2:3.
        Assert.Equal(grade.Bounds.Width, painel.ItemWidth * colunasEsperadas, 0.6);
        Assert.All(capas, c => Assert.Equal(c.Bounds.Width * 1.5, c.Bounds.Height, 1.5));
        var direita = capas.Take(colunasEsperadas).Max(c => c.TranslatePoint(new Point(c.Bounds.Width, 0), grade)!.Value.X);
        Assert.True(grade.Bounds.Width - 14 - direita <= 1, $"{nome}: sobra {grade.Bounds.Width - 14 - direita} à direita");
        Assert.False(view.FindControl<Grid>("TablePane")!.IsVisible);
        Assert.Equal(["Capas", "Tabela"], view.FindControl<ListBox>("ViewPick")!.Items.OfType<string>());
        Assert.Equal("Capas", view.FindControl<ListBox>("ViewPick")!.SelectedItem);
        // As duas peças têm o desenho e a régua mostra o marcador.
        Assert.NotNull(view.FindControl<AfsBench.App.Controls.Art.CpuArt>("CpuPic")!.Spec);
        Assert.NotNull(view.FindControl<AfsBench.App.Controls.Art.GpuArt>("GpuPic")!.Spec);
        Assert.True(view.FindControl<Border>("BalanceMark")!.IsEffectivelyVisible);
        // O FPS grande é o do jogo: o CS2 medido mostra 284.
        Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "284" && t.FontSize >= 40);

        // O fim das capas não passa do fim da página; com a página alta a coluna da esquerda cabe inteira (sem rolar)
        // e vai até o fim (sem buraco); na página baixa a coluna rola.
        var fimCapas = view.FindControl<ScrollViewer>("Scroll")!.TranslatePoint(new Point(0, view.FindControl<ScrollViewer>("Scroll")!.Bounds.Height), janela)!.Value.Y;
        Assert.True(fimCapas <= baixoPagina + 1, $"{nome}: as capas terminam em {fimCapas}, a página em {baixoPagina}");
        var esquerda = view.FindControl<Grid>("Left")!;
        var rolagemEsquerda = esquerda.GetVisualAncestors().OfType<ScrollViewer>().First();
        if (h >= 985)
        {
            Assert.True(rolagemEsquerda.Extent.Height <= rolagemEsquerda.Viewport.Height + 0.5, $"{nome}: a coluna Simular com rola ({rolagemEsquerda.Extent.Height} de {rolagemEsquerda.Viewport.Height})");
            var fimFator = view.FindControl<TextBlock>("FactorLine")!.TranslatePoint(new Point(0, view.FindControl<TextBlock>("FactorLine")!.Bounds.Height), janela)!.Value.Y;
            var fimCartao = rolagemEsquerda.TranslatePoint(new Point(0, rolagemEsquerda.Bounds.Height), janela)!.Value.Y;
            Assert.True(fimCartao - fimFator <= 6, $"{nome}: sobra {fimCartao - fimFator} embaixo da coluna Simular com");
        }
        else
            Assert.True(rolagemEsquerda.Extent.Height >= rolagemEsquerda.Viewport.Height - 0.5);
        // Em 1920 as capas enchem a altura: a área rolável vai até o fim da página (sem faixa vazia).
        if (h >= 985)
        {
            var scrollCapas = view.FindControl<ScrollViewer>("Scroll")!;
            var yCapas = scrollCapas.TranslatePoint(new Point(0, scrollCapas.Bounds.Height), janela)!.Value.Y;
            Assert.True(baixoPagina - yCapas <= 40, $"{nome}: faixa vazia de {baixoPagina - yCapas} embaixo das capas");
        }

        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        MachineArtTests.Salvar(bmp, nome + "-capas");
        bmp.Dispose();

        // ----- tabela: barra e o risco nos Hz do monitor -----
        view.FindControl<ListBox>("ViewPick")!.SelectedItem = "Tabela";
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.Equal("tabela", vm.View);
        Assert.True(view.FindControl<Grid>("TablePane")!.IsVisible);
        Assert.False(view.FindControl<ScrollViewer>("Scroll")!.IsVisible);
        var barras = view.GetVisualDescendants().OfType<FpsBar>().ToList();
        Assert.NotEmpty(barras);
        Assert.All(barras, b => Assert.Equal(75, b.Hz));
        Assert.Equal("FPS médio (o risco é o 75 Hz do seu monitor)", view.FindControl<TextBlock>("BarHeader")!.Text);
        var linhas = view.FindControl<ItemsControl>("Linhas")!;
        Assert.True(linhas.Bounds.Height > 100);
        var (tbmp, tpintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(tpintados > w * h / 2);
        MachineArtTests.Salvar(tbmp, nome + "-tabela");
        tbmp.Dispose();

        // Sem leitura do monitor, as barras não desenham o risco.
        var semHz = Vm(layout: null, comArte: true, semMonitor: true);
        semHz.View = "tabela";
        var (j2, v2, _) = Shell(semHz, w, h, temp);
        var barras2 = v2.GetVisualDescendants().OfType<FpsBar>().ToList();
        Assert.NotEmpty(barras2);
        Assert.All(barras2, b => { Assert.Null(b.Hz); Assert.Null(b.MarkPosition); });
        Assert.Equal("FPS médio", v2.FindControl<TextBlock>("BarHeader")!.Text);
        j2.Close();
        Dispatcher.UIThread.RunJobs();

        // O menu do banco de FPS usa os comandos do modelo.
        var botao = view.FindControl<Button>("DbButton")!;
        var flyout = Assert.IsType<Flyout>(botao.Flyout);
        flyout.ShowAt(botao);
        Dispatcher.UIThread.RunJobs();
        var conteudo = Assert.IsAssignableFrom<Control>(flyout.Content);
        var botoes = conteudo.GetVisualDescendants().OfType<Button>().ToList();
        Assert.Equal(2, botoes.Count);
        Assert.Same(vm.ExportCommand, botoes.Single(b => b.Name == "ExportButton").Command);
        Assert.Same(vm.ImportCommand, botoes.Single(b => b.Name == "ImportButton").Command);
        flyout.Hide();
        Dispatcher.UIThread.RunJobs();

        // De volta às capas.
        view.FindControl<ListBox>("ViewPick")!.SelectedItem = "Capas";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("capas", vm.View);

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task FpsEsperado_DentroDoPrograma_NasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        Tela(1920, 1040, "jogos-fps-esperado-1920", 6);
        Tela(1920, 985, "jogos-fps-esperado-985", 6);
        Tela(1366, 768, "jogos-fps-esperado-1366", 3);
    }), TestContext.Current.CancellationToken);

    // ---------- jogos do usuário ("Adicionar jogo") ----------

    private static EstimateViewModel VmComJogos(List<IReadOnlyList<CustomEstimateGame>> salvos, params CustomEstimateGame[] jogos)
    {
        var inv = Inv();
        var vm = new EstimateViewModel(() => inv, () => [], () => [.. Jogadas])
        {
            LoadCustomGames = () => jogos,
            SaveCustomGames = salvos.Add,
            LoadArt = null,
        };
        vm.Refresh();
        return vm;
    }

    [Fact]
    public void JogoDoUsuario_Adicionar_EntraNaListaComEtiquetaSeuJogo_EGuarda()
    {
        var salvos = new List<IReadOnlyList<CustomEstimateGame>>();
        var vm = VmComJogos(salvos);
        var antes = vm.Rows.Count;
        Assert.False(vm.HasCustom);

        vm.NewName = "  Meu Jogo  ";
        vm.NewSimilar = "Baldur's Gate 3";
        vm.NewHeaviness = 1.3;
        vm.AddCustomCommand.Execute(null);

        Assert.Equal(antes + 1, vm.Rows.Count);
        var linha = vm.Rows.Single(r => r.Name == "Meu Jogo");
        Assert.True(linha.IsCustom);
        Assert.Equal("seu jogo", linha.SourceTag);
        Assert.Contains("parecido com Baldur's Gate 3", linha.Genre);
        Assert.Contains("mais pesado (1,30x)", linha.Source);
        Assert.Contains(vm.Shown, r => r.Name == "Meu Jogo");
        Assert.Equal("", vm.NewName);
        Assert.True(vm.HasCustom);
        var guardado = Assert.Single(Assert.Single(salvos));
        Assert.Equal(new CustomEstimateGame("Meu Jogo", "Baldur's Gate 3", 1.3), guardado);

        // Mais pesado roda menos que o jogo parecido (mesma placa e mesmo processador).
        var parecido = vm.Rows.Single(r => r.Name == "Baldur's Gate 3");
        Assert.True(linha.AvgValue < parecido.AvgValue);
    }

    [Fact]
    public void JogoDoUsuario_Invalido_MostraAvisoENaoGuarda()
    {
        var salvos = new List<IReadOnlyList<CustomEstimateGame>>();
        var vm = VmComJogos(salvos, new CustomEstimateGame("Meu Jogo", "Dota 2", 1));
        vm.NewName = "   ";
        vm.AddCustomCommand.Execute(null);
        Assert.Equal("Escreva o nome do jogo.", vm.AddError);
        vm.NewName = "fortnite";
        vm.AddCustomCommand.Execute(null);
        Assert.Equal("Esse jogo já está na lista.", vm.AddError);
        vm.NewName = "MEU JOGO";
        vm.AddCustomCommand.Execute(null);
        Assert.Equal("Você já adicionou esse jogo.", vm.AddError);
        vm.NewName = "Outro";
        Assert.Null(vm.AddError);
        Assert.Empty(salvos);
        Assert.Single(vm.CustomItems);
    }

    [Fact]
    public void JogoDoUsuario_Remover_PedeConfirmacaoEmDoisPassos()
    {
        var salvos = new List<IReadOnlyList<CustomEstimateGame>>();
        var vm = VmComJogos(salvos, new CustomEstimateGame("Um", "Dota 2", 1), new CustomEstimateGame("Dois", "Dota 2", 0.8));
        var um = vm.CustomItems[0];
        var dois = vm.CustomItems[1];
        Assert.Contains(vm.Rows, r => r.Name == "Um" && r.IsCustom);

        // Confirmar sem pedir antes não remove nada.
        vm.ConfirmRemoveCustomCommand.Execute(um);
        Assert.Equal(2, vm.CustomItems.Count);
        Assert.Empty(salvos);

        vm.AskRemoveCustomCommand.Execute(um);
        Assert.True(um.Confirming);
        vm.AskRemoveCustomCommand.Execute(dois);
        Assert.False(um.Confirming);
        Assert.True(dois.Confirming);
        vm.CancelRemoveCustomCommand.Execute(dois);
        Assert.False(dois.Confirming);
        Assert.Equal(2, vm.CustomItems.Count);

        vm.AskRemoveCustomCommand.Execute(um);
        vm.ConfirmRemoveCustomCommand.Execute(um);
        Assert.Equal(["Dois"], vm.CustomItems.Select(i => i.Name));
        Assert.DoesNotContain(vm.Rows, r => r.Name == "Um");
        Assert.Equal("Dois", Assert.Single(Assert.Single(salvos)).Name);
    }

    [Fact]
    public void JogoDoUsuario_JogadoDeVerdade_MostraOMedido()
    {
        var vm = VmComJogos([], new CustomEstimateGame("Hollow Knight", "Dota 2", 1));
        var linha = Assert.Single(vm.Rows, r => r.Name == "Hollow Knight");
        Assert.True(linha.IsMeasured);
        Assert.Equal("medido", linha.SourceTag);
    }

    [Fact]
    public void JogoDoUsuario_IdaEVoltaPelasConfiguracoes()
    {
        using var temp = new TempPaths();
        var store = new SettingsStore(temp.Paths);
        store.Save(new AppSettings { CustomEstimateGames = [new("Meu Jogo", "Dota 2", 1.25)] });
        Assert.Equal(new CustomEstimateGame("Meu Jogo", "Dota 2", 1.25), Assert.Single(store.Load().CustomEstimateGames));
        var vm = new EstimateViewModel(() => Inv(), () => [], () => []) { LoadCustomGames = () => store.Load().CustomEstimateGames, SaveCustomGames = l => store.Save(store.Load() with { CustomEstimateGames = l }) };
        vm.Refresh();
        Assert.Contains(vm.Rows, r => r.Name == "Meu Jogo");
        vm.AskRemoveCustomCommand.Execute(vm.CustomItems[0]);
        vm.ConfirmRemoveCustomCommand.Execute(vm.CustomItems[0]);
        Assert.Empty(store.Load().CustomEstimateGames);
    }

    [Fact]
    public Task JogoDoUsuario_NomesLongos_NaoEstouramNemNasCapasNemNaTabelaNemNoMenu() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        var longo = new string('W', 60);
        var comEspacos = string.Join(' ', Enumerable.Repeat("Palavra", 8));
        foreach (var (w, h) in new[] { (1920, 1040), (1366, 768) })
        {
            using var temp = new TempPaths();
            var vm = VmComJogos([], new CustomEstimateGame(longo, "Cyberpunk 2077", 1.6), new CustomEstimateGame(comEspacos, "Baldur's Gate 3", 0.6));
            var (janela, view, _) = Shell(vm, w, h, temp);
            var limite = view.Bounds.Width;

            // A barra do alto cabe: nenhum botão passa da borda direita.
            foreach (var nome in new[] { "AddGameButton", "DbButton" })
            {
                var b = view.FindControl<Button>(nome)!;
                var direita = b.TranslatePoint(new Point(b.Bounds.Width, 0), view)!.Value.X;
                Assert.True(direita <= limite + 0.5, $"{w}: {nome} termina em {direita}, a tela em {limite}");
            }

            // Capas e tabela: os nomes dos jogos do usuário ficam dentro do cartão (cortados com reticências).
            foreach (var modo in new[] { "Capas", "Tabela" })
            {
                view.FindControl<ListBox>("ViewPick")!.SelectedItem = modo;
                Dispatcher.UIThread.RunJobs();
                janela.UpdateLayout();
                var textos = view.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && (t.Text == longo || t.Text == comEspacos)).ToList();
                Assert.NotEmpty(textos);
                foreach (var t in textos)
                {
                    var pai = t.GetVisualAncestors().OfType<Border>().First(a => a.Bounds.Width > t.Bounds.Width + 0.5 || a.Classes.Contains("cv") || a.Classes.Contains("field"));
                    var local = t.TranslatePoint(new Point(t.Bounds.Width, 0), pai)!.Value.X;
                    Assert.True(local <= pai.Bounds.Width + 0.5, $"{w} {modo}: nome estoura ({local} > {pai.Bounds.Width})");
                }
            }

            // O menu: cada nome fica dentro da faixa de 400 e a lista aparece.
            var botao = view.FindControl<Button>("AddGameButton")!;
            var flyout = Assert.IsType<Flyout>(botao.Flyout);
            flyout.ShowAt(botao);
            Dispatcher.UIThread.RunJobs();
            var painel = Assert.IsAssignableFrom<Control>(flyout.Content);
            Assert.Contains(painel.GetVisualDescendants().OfType<Button>(), b => b.Name == "AddGameConfirm");
            var lista = painel.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == "CustomList");
            Assert.True(lista.IsEffectivelyVisible);
            foreach (var t in lista.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Text is { Length: > 40 }))
                Assert.True(t.TranslatePoint(new Point(t.Bounds.Width, 0), painel)!.Value.X <= painel.Bounds.Width + 0.5, $"{w}: texto do menu passa da borda");
            // Os dois botões do remover em dois passos cabem na mesma linha.
            vm.AskRemoveCustomCommand.Execute(vm.CustomItems[0]);
            Dispatcher.UIThread.RunJobs();
            foreach (var b in lista.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible))
                Assert.True(b.TranslatePoint(new Point(b.Bounds.Width, 0), painel)!.Value.X <= painel.Bounds.Width + 0.5, $"{w}: botão passa da borda");
            flyout.Hide();
            Dispatcher.UIThread.RunJobs();
            janela.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }), TestContext.Current.CancellationToken);
}
