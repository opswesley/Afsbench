using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Hardware;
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

/// <summary>Ferramentas > Overclock na BIOS: a tela dentro do programa, nas duas larguras. Só leitura: nada mexe no PC.</summary>
[Collection("Headless")]
public sealed class OcGuideViewTests
{
    private static HardwareInventory Pc(string cpu, string maker, string model) => new(
        DateTimeOffset.Now, new OsInfo("Windows 11", "10.0", "26100", "64 bits"), new MotherboardInfo(maker, model, "American Megatrends", "5.11", null),
        [new CpuInfo(cpu, "Intel", 8, 16, 3200, 3600, null, null, "LGA 2011-3", [])], [], [], [], []);

    internal static OcGuideViewModel Xeon() =>
        new(() => Pc("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "Huananzhi", "X99-H9S"), () => [], () => false);

    private static OcGuideViewModel KnaZ() =>
        new(() => Pc("Intel(R) Core(TM) i5-12600K", "ASUSTeK COMPUTER INC.", "PRIME Z690-P"), () => [], () => false);

    private static (ShellView Janela, OcGuideView View) Shell(OcGuideViewModel vm, int w, int h, TempPaths temp, bool aviso = false)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => !aviso, hw, new SensorsViewModel(a => a()), ocGuide: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Ferramentas");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Overclock na BIOS");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<OcGuideViewModel>((_, _) => new OcGuideView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<OcGuideView>().Single());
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

    private static double Baixo(Control c, Visual raiz) => c.TranslatePoint(new Point(0, c.Bounds.Height), raiz)!.Value.Y;

    private static void Tela(OcGuideViewModel vm, int w, int h, string? nome, bool cabe, bool aviso = false)
    {
        using var temp = new TempPaths();
        var (janela, view) = Shell(vm, w, h, temp, aviso);
        var rotulo = nome ?? $"{w}x{h}";

        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var root = view.FindControl<Grid>("Root")!;
        Assert.True(cabe == view.FitsHeight, $"{rotulo}: FitsHeight {view.FitsHeight}, viewport {scroll.Viewport.Height}, extent {scroll.Extent.Height}");

        // Quadros do topo e os dois cartões de baixo: textos do PC do Lucas e o aviso de conta e risco.
        Assert.Equal("Overclock limitado", view.FindControl<Border>("Nivel")!.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        Assert.Equal("Intel Xeon E5-2667 v4", view.FindControl<TextBlock>("CpuNome")!.Text);
        Assert.Equal("Huananzhi X99-H9S", view.FindControl<TextBlock>("PlacaNome")!.Text);
        Assert.Equal("Chipset X99.", view.FindControl<TextBlock>("PlacaNota")!.Text);
        Assert.Equal("American Megatrends", view.FindControl<TextBlock>("PlacaBios")!.Text);
        Assert.Equal("5.11", view.FindControl<TextBlock>("PlacaBiosVersao")!.Text);
        Assert.Equal("8 núcleos, 16 threads", view.FindControl<TextBlock>("CpuNucleos")!.Text);
        Assert.Equal("3,2 a 3,6 GHz, LGA 2011-3", view.FindControl<TextBlock>("CpuClockTxt")!.Text!.Replace('.', ','));
        // O aviso vem logo depois da última checagem, sem vão.
        var ultima = view.FindControl<ItemsControl>("ListaChecks")!;
        var avisoFixo = view.FindControl<TextBlock>("Aviso")!;
        Assert.InRange(avisoFixo.TranslatePoint(new Point(0, 0), root)!.Value.Y - Baixo(ultima, root), 0, 24);
        Assert.Equal("Overclock é por sua conta e risco. Os passos são só orientação: o AfsBench e quem o fez não se responsabilizam por defeito, perda de garantia ou dado perdido.",
            view.FindControl<TextBlock>("Aviso")!.Text);
        // A barra de quatro níveis: duas acesas no Limitado.
        var barras = view.FindControl<StackPanel>("Barra")!.Children.OfType<Border>().ToList();
        Assert.Equal(4, barras.Count);
        Assert.Equal([true, true, false, false], barras.Select(b => b.Classes.Contains("on")));
        Assert.Equal(3, view.FindControl<ItemsControl>("ListaChecks")!.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("chk")));
        Assert.Equal(2, view.FindControl<ItemsControl>("ListaPassos")!.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("step")));
        // O caminho da BIOS sai em fonte mono.
        var caminho = view.FindControl<ItemsControl>("ListaPassos")!.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("path")).GetVisualDescendants().OfType<TextBlock>().Single();
        Assert.Contains("Cascadia", caminho.FontFamily.Name);

        // Sem vazio grande: os quadros do topo terminam no conteúdo, e os dois de baixo têm a mesma altura.
        Assert.InRange(view.FindControl<Grid>("Topo")!.Bounds.Height, 100, 240);
        var checks = view.FindControl<Border>("CartaoChecks")!;
        var passos = view.FindControl<Border>("CartaoPassos")!;
        Assert.True(Baixo(checks, root) <= Baixo(passos, root) + 1.5); // o cartão da esquerda termina no conteúdo
        Assert.True(Baixo(passos, root) <= root.Bounds.Height + 1, $"{rotulo}: o cartão passa do fim da página");
        Assert.All(new[] { "CpuNota", "PlacaNota", "Frase" }, n => Assert.True(view.FindControl<TextBlock>(n)!.Bounds.Height > 0));

        if (nome is not null)
        {
            var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
            Assert.True(pintados > w * h / 2, $"{rotulo}: só {pintados} pixels pintados");
            MachineArtTests.Salvar(bmp, nome);
            bmp.Dispose();
        }
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task OcGuide_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        Tela(Xeon(), 1920, 1040, "ferramentas-overclock-1920", cabe: true);
        Tela(Xeon(), 1366, 768, "ferramentas-overclock-1366", cabe: false);
        // Aviso de administrador aberto: a página tem uns 785 e cabe.
        Tela(Xeon(), 1920, 985, null, cabe: true, aviso: true);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task OcGuide_ProcessadorDestravado_MostraNivelBomEMaisPassos() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = KnaZ();
        var (janela, view) = Shell(vm, 1920, 1040, temp);
        Assert.Equal(OcLevel.Bom, vm.Level);
        Assert.Equal("Overclock bom", view.FindControl<Border>("Nivel")!.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        var barras = view.FindControl<StackPanel>("Barra")!.Children.OfType<Border>().ToList();
        Assert.Equal([true, true, true, false], barras.Select(b => b.Classes.Contains("on")));
        Assert.True(vm.Steps.Count >= 4);
        Assert.True(view.FindControl<ItemsControl>("ListaPassos")!.IsEffectivelyVisible);
        Assert.False(view.FindControl<TextBlock>("SemPassos")!.IsEffectivelyVisible);
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task OcGuide_Notebook_SemPassos_DizPorque() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = new OcGuideViewModel(() => Pc("Intel(R) Core(TM) i7-12700H", "LENOVO", "LNVNB161216"), () => [], () => true);
        var (janela, view) = Shell(vm, 1920, 1040, temp);
        Assert.Equal(OcLevel.Nenhum, vm.Level);
        Assert.False(vm.HasSteps);
        Assert.False(view.FindControl<ItemsControl>("ListaPassos")!.IsEffectivelyVisible);
        Assert.True(view.FindControl<TextBlock>("SemPassos")!.IsEffectivelyVisible);
        Assert.Equal([true, false, false, false], view.FindControl<StackPanel>("Barra")!.Children.OfType<Border>().Select(b => b.Classes.Contains("on")));
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task OcGuide_ProcessadorNaoReconhecido_FicaNeutro() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var vm = new OcGuideViewModel(() => Pc("Processador qualquer", "X", "Y"), () => [], () => false);
        var (janela, view) = Shell(vm, 1920, 1040, temp);
        Assert.Equal("Não reconhecemos este processador", view.FindControl<Border>("Nivel")!.GetVisualDescendants().OfType<TextBlock>().Single().Text);
        Assert.False(vm.IsNenhum);
        Assert.DoesNotContain(view.FindControl<StackPanel>("Barra")!.Children.OfType<Border>(), b => b.Classes.Contains("on"));
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);
}
