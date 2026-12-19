using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Games;
using AfsBench.Core.Sensors;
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

/// <summary>Jogos > Biblioteca: a tela inteira dentro do programa, nas duas larguras, com e sem a gaveta do perfil.</summary>
[Collection("Headless")]
public sealed class LibraryViewTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 21, 20, 0, 0, TimeSpan.Zero);

    // Nome, loja, FPS médio, tem perfil, jogo adicionado à mão
    private static readonly (string Nome, string Loja, int? Fps, bool Perfil, bool Manual)[] Jogos =
    [
        ("Counter-Strike 2", "Steam", 284, true, false), ("GTA V", "Steam", 97, false, false), ("Valorant", "Riot", 388, true, false),
        ("Elden Ring", "Steam", 58, false, false), ("Cyberpunk 2077", "Steam", 71, true, false), ("Fortnite", "Epic Games", 137, false, false),
        ("Baldur's Gate 3", "Steam", 82, false, false), ("Rust", "Steam", 94, false, false), ("PUBG", "Steam", 142, false, false),
        ("Minecraft", "Minecraft", 210, false, false), ("Apex Legends", "Steam", 163, true, false), ("BeamNG.drive", "Steam", null, false, false),
        ("Skyrim", "Steam", 120, false, false), ("Hollow Knight", "Portátil", null, false, true),
    ];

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

    private static Avalonia.Media.Imaging.Bitmap? CapaReal(string nome)
    {
        var arquivo = nome switch { "PUBG" => "pubg-battlegrounds", "Skyrim" => "skyrim-se", _ => System.Text.RegularExpressions.Regex.Replace(nome.ToLowerInvariant().Replace("'", "-"), "[^a-z0-9]+", "-").Trim('-') };
        var caminho = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AfsBench", "capas", arquivo + ".jpg");
        return File.Exists(caminho) ? new Avalonia.Media.Imaging.Bitmap(caminho) : null;
    }

    private static GameSessionRecord Partida(string nome, double fps) => new(Guid.NewGuid().ToString("N"),
        new GameInfo("x", nome, 1920, 1080, 60), null, null, T0, T0.AddMinutes(40),
        new FpsSummary(40, fps, 70, 30, 20, TimeSpan.FromMinutes(40), TimeSpan.Zero), []);

    internal static LibraryViewModel Vm(out List<string> abertos)
    {
        var cores = new[] { "#c07a2a", "#2a5bd0", "#d0402a", "#2a9d6b", "#8b3fd9", "#4a6cf7" };
        var perfis = new Dictionary<string, LaunchProfile>();
        var lancados = new List<string>();
        abertos = lancados;
        // Para as imagens do README: AFSBENCH_REALCOVERS=1 usa as capas de verdade que já estão no PC (pasta de capas do AfsBench).
        var reais = Environment.GetEnvironmentVariable("AFSBENCH_REALCOVERS") == "1";
        var Jogos = LibraryViewTests.Jogos.ToList();
        // Só entram jogos com capa real (nada de capa inventada na imagem de divulgação).
        if (reais) Jogos = Jogos.Where(j => CapaReal(j.Nome) is not null).ToList();
        // Logo do GTA VI (PNG transparente, fora do repositório): AFSBENCH_GTA6LOGO aponta o arquivo.
        var logoGta6 = Environment.GetEnvironmentVariable("AFSBENCH_GTA6LOGO");
        if (reais && logoGta6 is not null && File.Exists(logoGta6)) Jogos.Insert(0, ("Grand Theft Auto VI", "Epic Games", null, false, false));
        var jogos = Jogos.Select(j => new LibraryGame(@"C:\Jogos\" + j.Nome, j.Nome, j.Loja, j.Manual ? @"C:\Jogos\" + j.Nome + @"\x.exe" : "steam://rungameid/" + j.Nome.Length, j.Manual)).ToList();
        foreach (var (g, j) in jogos.Zip(Jogos).Where(t => t.Second.Perfil))
            perfis[LaunchProfile.KeyOf(g)] = new LaunchProfile { Priority = "high", HighPerfPlan = true, WinMode = "full", Res = "1920x1080", Hz = 75, Extra = "-novid -high", Helpers = [new HelperProgram(@"C:\Discord\Discord.exe")] };
        var vm = new LibraryViewModel(() => jogos, () => [.. Jogos.Where(j => j.Fps is not null).Select(j => Partida(j.Nome, j.Fps!.Value))],
            g => { lancados.Add(g.Name); return null; })
        {
            GetProfile = g => perfis.GetValueOrDefault(LaunchProfile.KeyOf(g)) ?? new LaunchProfile(),
            SaveProfile = (g, p) => perfis[LaunchProfile.KeyOf(g)] = p,
            PickGameFile = () => Task.FromResult<string?>(null),
            AddManual = (_, _, _) => { },
            RemoveManual = _ => { },
            PickHelperFile = () => Task.FromResult<string?>(null),
            PickCoverFile = () => Task.FromResult<string?>(null),
            SetCover = (_, _) => false,
            LoadFolders = () => [new FolderRow(@"D:\Jogos", true), new FolderRow(@"E:\Meus Jogos", false)],
            AddFolderSetting = _ => { },
            PickFolder = () => Task.FromResult<string?>(null),
            LoadGridKey = () => "", SaveGridKey = _ => { },
            DetectStyle = g => g.Name == "Counter-Strike 2" ? "source" : "generic",
            // Valorant, Minecraft e Hollow Knight ficam com o ícone do jogo; os outros com capa.
            LoadArt = g => reais && g.Name == "Grand Theft Auto VI" && logoGta6 is not null ? new GameArtImage(new Avalonia.Media.Imaging.Bitmap(logoGta6), false, new Rgb(214, 62, 160), true)
                : reais && CapaReal(g.Name) is { } real ? new GameArtImage(real, true) : g.Name switch
            {
                "Valorant" => new GameArtImage(Capa(Color.Parse("#ff4655")), false),
                "Minecraft" => new GameArtImage(Capa(Color.Parse("#3fae4a")), true, new Rgb(63, 174, 74), true), // PNG transparente (logo)
                "Hollow Knight" => null,
                _ => new GameArtImage(Capa(Color.Parse(cores[Math.Abs(g.Name.GetHashCode()) % cores.Length])), true),
            },
        };
        return vm;
    }

    private static (ShellView Janela, LibraryView View) Shell(LibraryViewModel vm, int w, int h, TempPaths temp)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => true, hw, new SensorsViewModel(a => a()), library: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Jogos");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Biblioteca");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<LibraryViewModel>((_, _) => new LibraryView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<LibraryView>().Single());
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
        var vm = Vm(out var abertos);
        // A atualização volta para a thread da tela: bombeia os jobs em vez de bloquear (bloquear travava o teste).
        var carga = vm.RefreshAsync();
        for (var i = 0; !carga.IsCompleted && i < 2000; i++)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }
        Assert.True(carga.IsCompleted);
        carga.GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();
        vm.LoadSettings();
        var (janela, view) = Shell(vm, w, h, temp);

        var capas = view.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("cv")).ToList();
        if (Environment.GetEnvironmentVariable("AFSBENCH_REALCOVERS") != "1") Assert.Equal(14, capas.Count);
        var grade = view.FindControl<VirtualGrid>("Capas")!;
        Assert.Equal(colunasEsperadas, grade.Columns);
        // Sem sobra à direita: a primeira linha vai de ponta a ponta da grade (cada capa tem 14 de vão, a grade
        // tem 14 de margem negativa), e as capas têm a proporção 2:3.
        Assert.Equal(grade.Bounds.Width, grade.Bounds.Width, 0.6);
        Assert.All(capas, c => Assert.Equal((c.Bounds.Width) * 1.5, c.Bounds.Height, 1.5));
        var direita = capas.Take(colunasEsperadas).Max(c => c.TranslatePoint(new Point(c.Bounds.Width, 0), grade)!.Value.X);
        Assert.True(grade.Bounds.Width - 14 - direita <= 1, $"{nome}: sobra {grade.Bounds.Width - 14 - direita} à direita");
        // "Adicionar jogo" é a última capa da grade.
        Assert.Single(view.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("addtile"));
        // Sem chaves de "Overlay ao jogar" e "Modo jogo ao jogar": o overlay e o modo jogo só ligam quando a pessoa liga.
        Assert.Empty(view.GetVisualDescendants().OfType<ToggleSwitch>());
        if (Environment.GetEnvironmentVariable("AFSBENCH_REALCOVERS") != "1")
            Assert.Equal(["Todas", "Epic Games", "Minecraft", "Riot", "Steam", LibraryRow.ManualStore], view.FindControl<ListBox>("Stores")!.Items.OfType<string>());
        Assert.False(view.FindControl<Drawer>("ProfileDrawer")!.IsVisible);

        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();

        // Configurações da Biblioteca abertas (pastas de jogos, chave do SteamGridDB, atualizar capas).
        view.FindControl<Expander>("LibrarySettings")!.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        var (cbmp, _) = MachineArtTests.Renderizar(janela, w, h);
        MachineArtTests.Salvar(cbmp, nome + "-config");
        cbmp.Dispose();
        view.FindControl<Expander>("LibrarySettings")!.IsExpanded = false;
        Dispatcher.UIThread.RunJobs();

        // A gaveta do perfil abre pelo botão Perfil (o Counter-Strike 2 já tem perfil) e fecha como Cancelar.
        vm.EditProfileCommand.Execute(vm.Games.First(g => g.Name == "Counter-Strike 2"));
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        var gaveta = view.FindControl<Drawer>("ProfileDrawer")!;
        Assert.True(gaveta.IsVisible);
        Assert.Equal("Perfil de Counter-Strike 2", gaveta.Title);
        Assert.NotEmpty(gaveta.GetVisualDescendants().OfType<ToggleSwitch>());
        var (gbmp, _) = MachineArtTests.Renderizar(janela, w, h);
        MachineArtTests.Salvar(gbmp, nome + "-gaveta");
        gbmp.Dispose();
        gaveta.Dismiss(DrawerDismissReason.Close);
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.IsEditing);
        Assert.False(gaveta.IsVisible);
        Assert.Empty(abertos); // nada foi aberto: o teste não aperta Jogar

        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Biblioteca_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        Tela(1920, 1040, "jogos-biblioteca-1920", 8);
        Tela(1366, 768, "jogos-biblioteca-1366", 6);
    }), TestContext.Current.CancellationToken);

    private static double Luminancia(Color c)
    {
        static double F(byte v) { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * F(c.R) + 0.7152 * F(c.G) + 0.0722 * F(c.B);
    }

    private static Color Sobre(Color frente, Color fundo)
    {
        var a = frente.A / 255.0;
        return Color.FromRgb((byte)(frente.R * a + fundo.R * (1 - a)), (byte)(frente.G * a + fundo.G * (1 - a)), (byte)(frente.B * a + fundo.B * (1 - a)));
    }

    // Bug do Lucas: o chip escolhido ("Todas") aparecia preto e sem texto. O texto do chip é um TextBlock e a cor dele
    // precisa contrastar com o fundo do chip em todos os ambientes, skins e nos modos claro e escuro.
    [Fact]
    public Task ChipEscolhido_TemTextoLegivel_EmTodosAmbientesSkinsEModos() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        var falhas = new List<string>();
        var testados = 0;
        try
        {
            foreach (var skin in AfsBench.App.Theme.Skins.All)
                foreach (var (ambiente, _) in AfsBench.App.Theme.Ambientes.All)
                    foreach (var modo in new[] { "escuro", "claro" })
                    {
                        AfsBench.App.Theme.SkinManager.Apply(skin.Id);
                        AfsBench.App.Theme.ThemeManager.Apply(ambiente, modo, systemIsLight: false);
                        // A regra global do App.axaml (todo TextBlock usa Afs.Text) é a causa do bug: ela passa por cima da cor
                        // herdada do chip. O teste a reproduz, senão o chip escolhido parece bom aqui e quebra no programa.
                        var app = Application.Current!;
                        var regraGlobal = new Avalonia.Styling.Style(x => Avalonia.Styling.Selectors.OfType(x, typeof(TextBlock)));
                        regraGlobal.Setters.Add(new Avalonia.Styling.Setter(TextBlock.ForegroundProperty, app.FindResource("Afs.Text")));
                        app.Styles.Add(regraGlobal);
                        var vm = new LibraryViewModel(() => [new LibraryGame(@"C:\a", "Jogo A", "Steam"), new LibraryGame(@"C:\b", "Jogo B", "Riot")], () => [], _ => null);
                        var carga = vm.RefreshAsync();
                        for (var i = 0; !carga.IsCompleted && i < 2000; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(2); }
                        carga.GetAwaiter().GetResult();
                        var view = new LibraryView { DataContext = vm, Width = 1200, Height = 600 };
                        var janela = new Window { Width = 1200, Height = 600, Content = view };
                        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
                        janela.Show();
                        Dispatcher.UIThread.RunJobs();
                        janela.UpdateLayout();
                        Dispatcher.UIThread.RunJobs();
                        var chip = view.FindControl<ListBox>("Stores")!.GetVisualDescendants().OfType<ListBoxItem>().First(c => c.IsSelected);
                        var texto = chip.GetVisualDescendants().OfType<TextBlock>().First();
                        var fundoBrush = chip.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First(p => p.Background is not null).Background as ISolidColorBrush;
                        var textoBrush = texto.Foreground as ISolidColorBrush;
                        var onde = $"{skin.Id}/{ambiente}/{modo}";
                        if (fundoBrush is null || textoBrush is null)
                            falhas.Add($"{onde}: pincel inesperado ({fundoBrush?.GetType().Name} / {textoBrush?.GetType().Name})");
                        else
                        {
                            // Fundo translúcido (vidro): conta sobre a cor da janela.
                            var janelaCor = (view.TryFindResource("Afs.Bg", janela.ActualThemeVariant, out var bg) && bg is ISolidColorBrush bgb) ? bgb.Color : Colors.Black;
                            var fundo = Sobre(fundoBrush.Color, janelaCor);
                            var frente = Sobre(textoBrush.Color, fundo);
                            double x = Luminancia(fundo), y = Luminancia(frente);
                            var contraste = (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
                            if (contraste < 4.5)
                                falhas.Add($"{onde}: contraste do chip escolhido {contraste:0.0}");
                        }
                        testados++;
                        janela.Close();
                        app.Styles.Remove(regraGlobal);
                        Dispatcher.UIThread.RunJobs();
                    }
        }
        finally
        {
            AfsBench.App.Theme.SkinManager.Apply("padrao");
            AfsBench.App.Theme.ThemeManager.Apply("noite", "escuro", systemIsLight: false);
        }
        Assert.True(testados >= 2 * AfsBench.App.Theme.Ambientes.All.Count, $"só {testados} combinações testadas");
        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }), TestContext.Current.CancellationToken);

    // As ações da capa aparecem no cartão (ao passar o mouse); o aviso de privacidade fica sempre à vista.
    [Fact]
    public Task Cartao_TemAcoesDeCapa_AvisoDePrivacidade_ECapaGeradaGrande() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = Vm(out _);
        var carga = vm.RefreshAsync();
        for (var i = 0; !carga.IsCompleted && i < 2000; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(5); }
        carga.GetAwaiter().GetResult();
        Dispatcher.UIThread.RunJobs();
        var (janela, view) = Shell(vm, 1920, 1040, temp);
        Assert.Equal(LibraryViewModel.CoverNote, view.FindControl<TextBlock>("CoverNote")!.Text);
        Assert.True(view.FindControl<TextBlock>("CoverNote")!.IsEffectivelyVisible);
        // Jogos só com ícone (Valorant, Minecraft) e sem imagem nenhuma (Hollow Knight) ganham a capa gerada grande, com o nome.
        var geradas = view.GetVisualDescendants().OfType<Border>().Where(b => b.Name == "GeneratedCover" && b.IsEffectivelyVisible).ToList();
        Assert.Equal(3, geradas.Count);
        Assert.All(geradas, g => Assert.True(g.Bounds.Width > 150 && g.Bounds.Height > 220, $"capa gerada {g.Bounds}"));
        Assert.All(geradas, g => Assert.NotNull(g.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "GeneratedName").Text));
        // Texto grande do nome: 22 px.
        Assert.All(geradas, g => Assert.Equal(22, g.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "GeneratedName").FontSize));
        // Nome e capa ficam dentro do Perfil (não soltos no cartão): o cartão só tem Jogar e Perfil.
        var cartoes = view.GetVisualDescendants().OfType<Border>().Where(x => x.Classes.Contains("cv")).ToList();
        Assert.NotEmpty(cartoes);
        Assert.All(cartoes, c => Assert.DoesNotContain(c.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.ChangeCoverCommand || b.Command == vm.RefreshCoverCommand || b.Command == vm.RemoveCoverCommand));
        Assert.All(cartoes, c => Assert.Contains(c.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.EditProfileCommand));
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        var (bmp, _) = MachineArtTests.Renderizar(janela, 1920, 1040);
        MachineArtTests.Salvar(bmp, "jogos-biblioteca-capas-geradas");
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);
}
