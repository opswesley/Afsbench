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

    private static GameSessionRecord Partida(string nome, double fps) => new(Guid.NewGuid().ToString("N"),
        new GameInfo("x", nome, 1920, 1080, 60), null, null, T0, T0.AddMinutes(40),
        new FpsSummary(40, fps, 70, 30, 20, TimeSpan.FromMinutes(40), TimeSpan.Zero), []);

    internal static LibraryViewModel Vm(out List<string> abertos)
    {
        var cores = new[] { "#c07a2a", "#2a5bd0", "#d0402a", "#2a9d6b", "#8b3fd9", "#4a6cf7" };
        var perfis = new Dictionary<string, LaunchProfile>();
        var lancados = new List<string>();
        abertos = lancados;
        var jogos = Jogos.Select(j => new LibraryGame(@"C:\Jogos\" + j.Nome, j.Nome, j.Loja, j.Manual ? @"C:\Jogos\" + j.Nome + @"\x.exe" : "steam://rungameid/" + j.Nome.Length, j.Manual)).ToList();
        foreach (var (g, j) in jogos.Zip(Jogos).Where(t => t.Second.Perfil))
            perfis[LaunchProfile.KeyOf(g)] = new LaunchProfile { Priority = "high", HighPerfPlan = true, WinMode = "full", Res = "1920x1080", Hz = 75, Extra = "-novid -high", Helpers = [new HelperProgram(@"C:\Discord\Discord.exe")] };
        var vm = new LibraryViewModel(() => jogos, () => [.. Jogos.Where(j => j.Fps is not null).Select(j => Partida(j.Nome, j.Fps!.Value))],
            g => { lancados.Add(g.Name); return null; }, () => { }, () => Task.CompletedTask)
        {
            GetProfile = g => perfis.GetValueOrDefault(LaunchProfile.KeyOf(g)) ?? new LaunchProfile(),
            SaveProfile = (g, p) => perfis[LaunchProfile.KeyOf(g)] = p,
            PickGameFile = () => Task.FromResult<string?>(null),
            AddManual = (_, _, _) => { },
            RemoveManual = _ => { },
            PickHelperFile = () => Task.FromResult<string?>(null),
            // Valorant, Minecraft e Hollow Knight ficam com o ícone do jogo; os outros com capa.
            LoadArt = g => g.Name switch
            {
                "Valorant" or "Minecraft" => new GameArtImage(Capa(Color.Parse("#ff4655")), false),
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
        var (janela, view) = Shell(vm, w, h, temp);

        var capas = view.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("cv")).ToList();
        Assert.Equal(14, capas.Count);
        Assert.Equal(colunasEsperadas, view.Colunas);
        // Sem sobra à direita: a primeira linha vai de ponta a ponta da grade (cada capa tem 14 de vão, a grade
        // tem 14 de margem negativa), e as capas têm a proporção 2:3.
        var grade = view.FindControl<ItemsControl>("Capas")!;
        var painel = grade.GetVisualDescendants().OfType<WrapPanel>().First();
        Assert.Equal(grade.Bounds.Width, painel.ItemWidth * colunasEsperadas, 0.6);
        Assert.All(capas, c => Assert.Equal((c.Bounds.Width) * 1.5, c.Bounds.Height, 1.5));
        var direita = capas.Take(colunasEsperadas).Max(c => c.TranslatePoint(new Point(c.Bounds.Width, 0), grade)!.Value.X);
        Assert.True(grade.Bounds.Width - 14 - direita <= 1, $"{nome}: sobra {grade.Bounds.Width - 14 - direita} à direita");
        // "Adicionar jogo" é a última capa da grade.
        Assert.Single(view.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("addtile"));
        Assert.Equal(2, view.GetVisualDescendants().OfType<ToggleSwitch>().Count());
        Assert.Equal(["Todas", "Epic Games", "Minecraft", "Riot", "Steam", LibraryRow.ManualStore], view.FindControl<ListBox>("Stores")!.Items.OfType<string>());
        Assert.False(view.FindControl<Drawer>("ProfileDrawer")!.IsVisible);

        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();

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
}
