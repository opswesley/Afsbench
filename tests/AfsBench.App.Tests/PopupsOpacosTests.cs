using AfsBench.App.Theme;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Storage;
using AfsBench.Core.Sensors;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

// Popups do dock (Relatórios) e menus: superfície opaca em toda skin e o botão do dock sem estado preso.
[Collection("Headless")]
public sealed class PopupsOpacosTests : IDisposable
{
    private readonly TempPaths temp = new();
    public void Dispose() => temp.Dispose();

    private ShellView NovoShell(out ShellViewModel vm)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        vm = new ShellViewModel(() => true, hw, new SensorsViewModel(a => a()));
        var janela = new ShellView { Width = 1400, Height = 900, DataContext = vm };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        return janela;
    }

    // Rework.axaml + Fluent + ícones, como no programa (os popups precisam do estilo e da camada de sobreposição).
    internal static void ComRework(Action corpo) => MachineArtTests.ComTemaDeVerdade(() =>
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

    [Fact]
    public Task Relatorios_FecharSemEscolher_NaoDeixaBotaoPreso() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        var janela = NovoShell(out var vm);
        var botao = janela.FindControl<ToggleButton>("ReportButton")!;
        var popup = janela.GetLogicalDescendants().OfType<Popup>().Single();
        vm.ReportMenuOpen = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(botao.IsChecked);
        Assert.True(popup.IsOpen);

        popup.Close(); // o mesmo caminho do "clique fora" (light dismiss)
        Dispatcher.UIThread.RunJobs();
        Assert.False(vm.ReportMenuOpen);
        Assert.False(botao.IsChecked);
        Assert.DoesNotContain(":checked", botao.Classes);
        janela.Close();
    }), TestContext.Current.CancellationToken);

    private static double Luz(Color c)
    {
        static double L(byte v) { var x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
    }

    private static double Contraste(Color a, Color b)
    {
        var (x, y) = (Luz(a), Luz(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static Color Cor(string chave)
    {
        Assert.True(Application.Current!.TryGetResource(chave, null, out var v), chave);
        return ((SolidColorBrush)v!).Color;
    }

    private static void Confere(IBrush? fundo, string onde)
    {
        var cor = Assert.IsType<SolidColorBrush>(fundo).Color;
        Assert.True(cor.A == 255, $"{onde}: fundo do popup com alfa {cor.A}");
        var c = Contraste(cor, Cor("Afs.Text"));
        Assert.True(c >= 4.5, $"{onde}: contraste {c:0.0}");
    }

    // Em toda skin e tema, o que abre por cima (menu do dock, Flyout, lista do ComboBox, dica) tem fundo opaco e texto legível.
    [Fact]
    public Task Popups_FundoOpaco_EmTodasAsSkinsETemas() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        try
        {
            VidroJanela.SimularSuporte(true);
            foreach (var skin in Skins.All)
                foreach (var (amb, modo) in new[] { ("noite", "escuro"), ("papel", "claro") })
                {
                    SkinManager.Apply(skin.Id);
                    ThemeManager.Apply(amb, modo, systemIsLight: false);
                    var onde = $"{skin.Id}/{amb}";

                    // Menu do dock (Relatórios)
                    var janela = NovoShell(out var vm);
                    var popup = janela.GetLogicalDescendants().OfType<Popup>().Single();
                    vm.ReportMenuOpen = true;
                    Dispatcher.UIThread.RunJobs();
                    Assert.True(popup.IsOpen, onde);
                    Confere(Assert.IsType<Border>(popup.Child).Background, onde + " dock");
                    vm.ReportMenuOpen = false;
                    janela.Close();

                    // Flyout, ComboBox e dica numa janela só
                    var botao = new Button { Content = "Exportar" };
                    var flyout = new Flyout { Content = new TextBlock { Text = "Exportar banco" } };
                    var combo = new ComboBox { ItemsSource = new[] { "A", "B" }, SelectedIndex = 0 };
                    var dica = new Button { Content = "x" };
                    ToolTip.SetTip(dica, "dica");
                    var raiz = new Window { Width = 400, Height = 300, Content = new StackPanel { Children = { botao, combo, dica } } };
                    raiz.Show();
                    Dispatcher.UIThread.RunJobs();
                    flyout.ShowAt(botao);
                    Dispatcher.UIThread.RunJobs();
                    var apresentador = flyout.Content is Visual v ? v.GetVisualAncestors().OfType<FlyoutPresenter>().First() : null;
                    Confere(Assert.IsType<FlyoutPresenter>(apresentador).Background, onde + " flyout");
                    flyout.Hide();
                    combo.IsDropDownOpen = true;
                    Dispatcher.UIThread.RunJobs();
                    var pop = combo.GetVisualDescendants().OfType<Popup>().First();
                    var borda = ((Visual)pop.Child!).GetSelfAndVisualDescendants().OfType<Border>().First(b => b.Name == "PopupBorder");
                    Confere(borda.Background, onde + " combo");
                    combo.IsDropDownOpen = false;
                    raiz.Close();
                    Dispatcher.UIThread.RunJobs();
                }
        }
        finally
        {
            VidroJanela.SimularSuporte(true);
            LightMode.Apply(false);
            SkinManager.Apply("padrao");
            ThemeManager.Apply("noite", "escuro", systemIsLight: false);
        }
    }), TestContext.Current.CancellationToken);
}
