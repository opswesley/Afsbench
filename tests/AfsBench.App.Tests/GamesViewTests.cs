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

    private static readonly GameInfo Fortnite = new("fn.exe", "Fortnite", 1920, 1080, 75);
    // Como o port de GTA VI do Lucas: o título da janela traz o FPS (o nome mostrado vem limpo, e dá para trocar).
    private static readonly GameInfo Gta = new("gta5.exe", "Americas | larp 857 fps 1.2 ms/frame 1 draws/frame", 1920, 1080, 75);

    /// <summary>Capa de mentira (um degradê) no tamanho de uma capa pequena.</summary>
    /// <summary>Para as imagens do README: com AFSBENCH_REALCOVERS=1 usa as capas de verdade do cache local do AfsBench.</summary>
    private static Avalonia.Media.Imaging.Bitmap? RealCover(string exe)
    {
        if (Environment.GetEnvironmentVariable("AFSBENCH_REALCOVERS") != "1") return null;
        var e = exe.ToLowerInvariant();
        var arquivo = e.Contains("cs2") ? "counter-strike-2" : e.Contains("fortnite") || e == "fn.exe" ? "fortnite" : null;
        if (arquivo is null) return null;
        var caminho = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AfsBench", "capas", arquivo + ".jpg");
        return File.Exists(caminho) ? new Avalonia.Media.Imaging.Bitmap(caminho) : null;
    }

    private static Avalonia.Media.Imaging.WriteableBitmap Capa(Color cor)
    {
        var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(60, 80), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using var fb = bmp.Lock();
        var linha = new byte[fb.RowBytes];
        for (var y = 0; y < 80; y++)
        {
            for (var x = 0; x < 60; x++)
            {
                var f = y / 80.0;
                linha[x * 4] = (byte)(cor.B * (1 - f) + 30 * f);
                linha[x * 4 + 1] = (byte)(cor.G * (1 - f) + 20 * f);
                linha[x * 4 + 2] = (byte)(cor.R * (1 - f) + 40 * f);
                linha[x * 4 + 3] = 255;
            }
            System.Runtime.InteropServices.Marshal.Copy(linha, 0, fb.Address + y * fb.RowBytes, fb.RowBytes);
        }
        return bmp;
    }

    /// <summary>Partidas e gravações antigas de três jogos, como no PC do Lucas (o GTA V fica sem capa).</summary>
    private static void GravarHistorico(GameStore store)
    {
        var agora = DateTimeOffset.Now;
        (GameInfo Jogo, int Min, int Medio, int Max, int Baixo, int Minutos, string[]? Gargalo)[] partidas =
        [
            (Cs2, 152, 284, 410, 158, 72, null), (Fortnite, 95, 171, 238, 108, 48, ["O processador segurando em 61% do tempo"]),
            (Cs2, 160, 289, 405, 161, 55, ["Sem gargalo claro", "Monitor em 60 Hz, aceita 75 Hz: dá para subir nas configurações de vídeo do Windows"]),
            (Gta, 52, 96, 128, 72, 130, ["A placa de vídeo segurando em 48% do tempo", "O processador segurando em 22% do tempo"]),
            (Cs2, 149, 279, 398, 155, 38, null), (Fortnite, 58, 102, 140, 70, 65, null),
        ];
        for (var i = 0; i < partidas.Length; i++)
        {
            var (jogo, mn, md, mx, lo, min, gargalo) = partidas[i];
            var ini = agora.AddDays(-i - 1);
            store.Save(new GameSessionRecord("s" + i, jogo, "RTX 5060", "Ryzen 7 5700X", ini, ini.AddMinutes(min),
                new FpsSummary(mn, md, mx, lo, lo - 10, TimeSpan.FromMinutes(min)), [], gargalo));
        }
        var notas = new[] { "Baixo, sem MSAA", "Alto, MSAA 4x", null, "Épico, DLSS Qualidade", "Muito alto" };
        var jogos = new[] { Cs2, Cs2, Fortnite, Fortnite, Gta };
        for (var i = 0; i < 5; i++)
        {
            var ini = agora.AddHours(-30 * (i + 1));
            store.Save(new CaptureRecord("g" + i, jogos[i], notas[i], "RTX 5060", "Ryzen 7 5700X", ini, ini.AddSeconds(60),
                new FpsSummary(60 + i * 20, 100 + i * 45, 140 + i * 70, 70 + i * 18, 60, TimeSpan.FromMinutes(1))));
        }
    }

    internal static GamesViewModel Vm(TempPaths temp)
    {
        var store = new GameStore(temp.Paths);
        var settings = new SettingsStore(temp.Paths);
        var tracker = new GameTracker(new Frames(), new NoWindows(), store, settings.Load, () => (null, null), new FakeTimeProvider());
        var vm = new GamesViewModel(tracker, store, settings, a => a()) { RamMode = RamModeViewTests.Vm(temp, settings) };
        GravarHistorico(store);
        vm.FindArt = g => RealCover(g.ExeName) is { } real ? new GameArtImage(real, true) : g.ExeName == "gta5.exe" ? null : new GameArtImage(Capa(g.ExeName == "cs2.exe" ? Color.Parse("#c07a2a") : Color.Parse("#2a5bd0")), true);
        vm.Start();
        vm.Tab = "agora";
        vm.Apply(new LiveGameState(Cs2, 287, 3.5, Resumo, null, null)
        {
            Warning = new BottleneckVerdict(Bottleneck.Cpu, "LIMITADO PELA CPU", "UMA THREAD NO MÁXIMO"),
        });
        for (var i = 0; i < 8; i++)
            vm.OnCaptureSaved(new CaptureRecord("c" + i, Cs2, null, "RTX 5060", "Ryzen 7 5700X", DateTimeOffset.Now.AddHours(-i - 1), DateTimeOffset.Now.AddHours(-i - 1).AddSeconds(60), Resumo));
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
        }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);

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

    private static void TelaOverlay(GamesViewModel vm, string nome, int w, int h, TempPaths temp)
    {
        // A galeria vem fechada; este teste confere os 31 cartões, então abre.
        Assert.False(vm.GalleryOpen);
        vm.GalleryOpen = true;
        var (janela, view, _) = Shell(vm, w, h, temp, "Overlay");
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var raiz = view.FindControl<Grid>("OverlayRoot")!;
        Assert.True(raiz.IsEffectivelyVisible);
        Assert.False(view.FindControl<Grid>("NowRoot")!.IsVisible);
        Assert.False(view.FindControl<Grid>("HistoryRoot")!.IsVisible);
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");

        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        // O monitor das posições cabe inteiro na tela, com os 8 pontos.
        var seletor = Assert.Single(view.GetVisualDescendants().OfType<MonitorPositionPicker>());
        Assert.Equal(8, seletor.Spots.Count);
        // A galeria inteira (76 modelos), um só escolhido.
        Assert.Equal(76, view.GetVisualDescendants().OfType<AfsBench.App.Overlay.OverlayThumb>().Count());
        Assert.Single(view.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("mc") && b.Classes.Contains("sel"));
        Assert.All(view.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("mc")), b => Assert.True(b.Bounds.Width > 200, $"{nome}: cartao {b.Bounds.Width} em {b.Bounds.X} item {view.GetVisualDescendants().OfType<WrapPanel>().First().ItemWidth} todos {string.Join(',', view.GetVisualDescendants().OfType<Border>().Where(q => q.Classes.Contains("mc")).Select(q => (int)q.Bounds.Width))}"));
        // Nada de texto cortado nos cartões de cima.
        foreach (var t in raiz.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.TextWrapping == TextWrapping.Wrap))
            Assert.True(t.DesiredSize.Height <= t.Bounds.Height + 1, $"{nome}: texto cortado: {t.Text}");
        // Sem faixa vazia: os dois cartões de cima têm a mesma altura.
        var cartoes = raiz.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("pc")).Take(2).ToList();
        Assert.Equal(cartoes[0].Bounds.Height, cartoes[1].Bounds.Height, 1);
        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();

        // O fim da página (a última linha de modelos) também é desenhado.
        scroll.Offset = new Vector(0, scroll.Extent.Height);
        Dispatcher.UIThread.RunJobs();
        var (fim, _) = MachineArtTests.Renderizar(janela, w, h);
        MachineArtTests.Salvar(fim, nome + "-fim");
        fim.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Overlay_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = Vm(temp);
        vm.Tab = "overlay";
        TelaOverlay(vm, "jogos-overlay-1920", 1920, 1040, temp);
        vm.GalleryOpen = false;
        TelaOverlay(vm, "jogos-overlay-1366", 1366, 768, temp);

        // Só favoritos: tirar a estrela de um modelo o tira da lista filtrada.
        var antes = vm.Styles.Count(x => x.IsFavorite);
        vm.OnlyFavorites = true;
        Assert.Equal(antes, vm.VisibleStyles.Count());
        vm.ToggleFavoriteCommand.Execute(vm.Styles.First(x => x.IsFavorite));
        Assert.Equal(antes - 1, vm.VisibleStyles.Count());
        vm.OnlyFavorites = false;
    }), TestContext.Current.CancellationToken);

    private static void TelaHistorico(GamesViewModel vm, string nome, int w, int h, bool cabe, TempPaths temp)
    {
        var (janela, view, pagina) = Shell(vm, w, h, temp, "Histórico");
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        Assert.True(view.FindControl<Grid>("HistoryRoot")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<Grid>("NowRoot")!.IsVisible);
        Assert.False(view.FindControl<Grid>("OverlayRoot")!.IsVisible);
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        Assert.Equal(cabe, view.HistoryFitsHeight);

        var baixo = pagina.TranslatePoint(new Point(0, pagina.Bounds.Height), janela)!.Value.Y;
        var partidas = view.FindControl<Border>("SessionsCard")!;
        if (cabe)
        {
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
            var y = partidas.TranslatePoint(new Point(0, partidas.Bounds.Height), janela)!.Value.Y;
            Assert.True(baixo - y <= 12, $"{nome}: as partidas terminam em {y}, a página em {baixo}");
        }
        else
            Assert.True(scroll.Extent.Height >= scroll.Viewport.Height - 0.5);

        // As linhas, as anotações e as etiquetas de gargalo.
        var capturas = view.FindControl<ScrollViewer>("CapturesScroll")!;
        Assert.Equal(vm.Captures.Count, capturas.GetVisualDescendants().OfType<TextBox>().Count(t => t.Classes.Contains("note")));
        var etiquetas = view.FindControl<ScrollViewer>("SessionsScroll")!.GetVisualDescendants().OfType<Border>()
            .Where(b => b.Classes.Contains("tag") && b.Classes.Contains("warn") && b.IsEffectivelyVisible).ToList();
        Assert.Equal(2, etiquetas.Count);
        Assert.Equal(6, view.FindControl<ScrollViewer>("SessionsScroll")!.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("tr")));

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Historico_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = Vm(temp);
        vm.Tab = "historico";
        // Ao abrir o Histórico, cada linha pega a capa do jogo; o GTA V não tem e fica sem.
        Assert.All(vm.Captures.Where(c => c.Info.ExeName != "gta5.exe"), c => Assert.NotNull(c.Art));
        Assert.All(vm.Captures.Where(c => c.Info.ExeName == "gta5.exe"), c => Assert.Null(c.Art));
        TelaHistorico(vm, "jogos-historico-1920", 1920, 1040, cabe: true, temp);
        TelaHistorico(vm, "jogos-historico-985", 1920, 985, cabe: true, temp);
        TelaHistorico(vm, "jogos-historico-1366", 1366, 768, cabe: false, temp);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Historico_NomeNuncaTemFps_LapisTrocaOnome_ELimparPedeConfirmacao() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = Vm(temp);
        vm.Tab = "historico";
        var (janela, view, _) = Shell(vm, 1600, 900, temp, "Histórico");
        // O título dinâmico não chega à tela.
        var nomes = view.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
        Assert.DoesNotContain(nomes, n => n.Contains("fps 1.2 ms", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Americas", nomes);
        // Cada linha tem o lápis; a sem imagem tem o quadradinho colorido.
        Assert.Equal(vm.Captures.Count + vm.Sessions.Count, view.GetVisualDescendants().OfType<Button>().Count(b => b.Command is { } && b.Command == (b.DataContext as ArtRow)?.StartRenameCommand));

        // "Limpar histórico" só pede; os botões de confirmar aparecem e nada some.
        var antes = vm.Captures.Count;
        var limpar = view.FindControl<Button>("ClearCapturesButton")!;
        Assert.True(limpar.IsEffectivelyVisible);
        Assert.False(view.FindControl<Button>("ConfirmClearCapturesButton")!.IsEffectivelyVisible);
        limpar.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.True(view.FindControl<Button>("ConfirmClearCapturesButton")!.IsEffectivelyVisible);
        Assert.False(limpar.IsEffectivelyVisible);
        Assert.Equal(antes, vm.Captures.Count);
        // Editando o nome de uma linha de partida.
        var linha = vm.Sessions.First(s => s.ExeName == "gta5.exe");
        linha.StartRenameCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        var (bmp, _) = MachineArtTests.Renderizar(janela, 1600, 900);
        MachineArtTests.Salvar(bmp, "jogos-historico-editando-confirmando");
        bmp.Dispose();
        linha.RenameText = "GTA VI";
        linha.ConfirmRenameCommand.Execute(null);
        Assert.All(vm.Captures.Concat<ArtRow>(vm.Sessions).Where(r => r.ExeName == "gta5.exe"), r => Assert.Equal("GTA VI", r.Game));
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Agora_JogoSemImagem_MostraQuadroColorido_ELapisTrocaONome() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = Vm(temp);
        vm.Apply(new LiveGameState(Gta, 80, 3.5, Resumo, null, null));
        var (janela, view, _) = Shell(vm, 1600, 900, temp, "Agora");
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.Equal("Americas", view.FindControl<TextBlock>("GameTitle")!.Text);
        Assert.True(view.FindControl<Border>("NowTile")!.IsEffectivelyVisible);
        Assert.True(view.FindControl<Button>("NowRenameButton")!.IsEffectivelyVisible);
        var (a, _) = MachineArtTests.Renderizar(janela, 1600, 900);
        MachineArtTests.Salvar(a, "jogos-agora-port-sem-imagem");
        a.Dispose();
        vm.StartNowRenameCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.True(view.FindControl<Grid>("NowRenameBox")!.IsEffectivelyVisible);
        var (b, _) = MachineArtTests.Renderizar(janela, 1600, 900);
        MachineArtTests.Salvar(b, "jogos-agora-port-editando-nome");
        b.Dispose();
        // Sem jogo aberto o controle de sempre volta e o lápis some.
        vm.CancelNowRenameCommand.Execute(null);
        vm.Apply(LiveGameState.Idle);
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Assert.False(view.FindControl<Border>("NowTile")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<Button>("NowRenameButton")!.IsEffectivelyVisible);
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public void Gargalo_DaPartida_SeparaOQueSegura_DaDicaDoMonitor()
    {
        var linha = new SessionRow("01/01 10:00", "CS2", "1h12", "1920×1080", "1", "2", "3", "1", "", "Sem gargalo claro · Monitor em 60 Hz, aceita 75 Hz: sobe");
        Assert.False(linha.HasBottleneckTag);
        Assert.True(linha.NoBottleneckTag);
        Assert.StartsWith("Monitor em 60 Hz", linha.MonitorHint);
        var com = new SessionRow("01/01 10:00", "CS2", "1h12", "1920×1080", "1", "2", "3", "1", "", "O processador segurando em 61% do tempo");
        Assert.Equal("O processador segurando em 61% do tempo", com.BottleneckTag);
        Assert.Null(com.MonitorHint);
    }

    [Theory]
    [InlineData(0, "0 gravações salvas")]
    [InlineData(1, "1 gravação salva")]
    [InlineData(2, "2 gravações salvas")]
    public void GravacoesSalvas_UsaSingularEPlural(int n, string esperado) =>
        Assert.Equal(esperado, CountTextConverter.Instance.Convert(n, typeof(string), "gravação salva|gravações salvas", System.Globalization.CultureInfo.InvariantCulture));
}
