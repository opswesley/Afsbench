using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Sharing;
using AfsBench.Core.Storage;
using AfsBench.Windows.Inventory;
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

/// <summary>Benchmarks > Resultados: a tela inteira dentro do programa, antes e depois da memória, nas duas larguras.</summary>
[Collection("Headless")]
public sealed class CompareViewTests
{
    private static (ShellView Janela, CompareView View) Shell(CompareViewModel vm, int w, int h, TempPaths temp)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => true, hw, new SensorsViewModel(a => a()), compare: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Benchmarks");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Resultados");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<CompareViewModel>((_, _) => new CompareView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        return (janela, janela.GetVisualDescendants().OfType<CompareView>().Single());
    }

    private static void Tela(CompareViewModel vm, string nome, int w, int h, bool largo, bool cabe, TempPaths temp)
    {
        var (janela, view) = Shell(vm, w, h, temp);
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");

        Assert.Equal(largo, view.IsWide);
        Assert.Equal(cabe, view.FitsHeight);
        Assert.InRange(view.RowMin, CompareView.RowTight, CompareView.RowMax);

        // Duas colunas lado a lado em 1920; uma embaixo da outra em 1366.
        var esquerda = view.FindControl<StackPanel>("LeftCol")!;
        var direita = view.FindControl<StackPanel>("RightCol")!;
        var xE = esquerda.TranslatePoint(new Point(0, 0), view)!.Value;
        var xD = direita.TranslatePoint(new Point(0, 0), view)!.Value;
        if (largo)
            Assert.True(xD.X > xE.X + esquerda.Bounds.Width, $"{nome}: a coluna da direita não está ao lado");
        else
            Assert.True(xD.Y >= xE.Y + esquerda.Bounds.Height, $"{nome}: a coluna da direita não está embaixo");

        // Em 1920 a página tem a altura visível e não rola; em 1366 a página inteira rola.
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        if (cabe)
            Assert.True(scroll.Extent.Height <= scroll.Viewport.Height + 0.5, $"{nome}: a página rola ({scroll.Extent.Height} de {scroll.Viewport.Height})");
        else
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height, $"{nome}: a página coube sem rolar?");

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task Resultados_DentroDoPrograma_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        // Como no App.axaml: ícones, Fluent e o Rework no nível do aplicativo.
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
            var store = new BundleStore(temp.Paths);
            store.Save(ResultSamples.Bundle("Memória a 2400", ResultSamples.Antes, false));
            var vm = ResultSamples.Vm(store, Path.Combine(temp.Paths.Root, "docs"));
            vm.Refresh();
            Assert.True(vm.HasRows);
            Tela(vm, "resultados-1920", 1920, 1040, largo: true, cabe: true, temp);
            Tela(vm, "resultados-1366", 1366, 768, largo: false, cabe: false, temp);
        }
        finally
        {
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);
}
