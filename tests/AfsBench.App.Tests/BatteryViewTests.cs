using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AfsBench.Windows.Inventory;
using Microsoft.Extensions.Logging.Abstractions;

namespace AfsBench.App.Tests;

/// <summary>Hardware > Bateria: a tela dentro do programa, nas duas larguras, com bateria falsa (o PC do Lucas é de mesa). Só leitura.</summary>
[Collection("Headless")]
public sealed class BatteryViewTests
{
    private static KeyValuePair<string, string> M(string k, string v) => new(k, v);

    internal static BatteryReport Cheia() => new("Bateria", "SMP · 76% de carga", "Estavel", "SAUDÁVEL", "Desgaste de 12%, normal para uma bateria com uso.",
    [
        M("Carga atual", "76%"), M("Estado", "Descarregando"), M("Autonomia estimada", "3h 20min"), M("Capacidade de projeto", "50,0 Wh"),
        M("Capacidade máxima atual", "44,0 Wh"), M("Desgaste", "12,0%"), M("Ciclos de carga", "312"), M("Tensão", "11,52 V"),
        M("Consumo atual", "9,8 W"), M("Fabricante", "SMP"), M("Modelo", "L20M3PC2"), M("Química", "Polímero de lítio")
    ], WearPercent: 12.0, ChargePercent: 76, Cycles: 312, OnAc: false, RunMinutes: 200, DesignWh: 50.0, FullWh: 44.0);

    internal static BatteryReport SemLeitura() => new("Bateria", "", "SemDado", "SEM DADOS", "O Windows não informou a capacidade de projeto ou a atual, então o desgaste não pôde ser calculado.", []);

    internal static BatteryViewModel Vm(params BatteryReport[] r)
    {
        var vm = new BatteryViewModel(() => r);
        foreach (var x in r)
            vm.Cards.Add(new BatteryCard(x));
        return vm;
    }

    private static (ShellView Janela, BatteryView View) Shell(BatteryViewModel vm, int w, int h, TempPaths temp, bool aviso = false)
    {
        var hw = new HardwareViewModel(new FakeCollector(), new InventoryStore(temp.Paths), NullLogger<HardwareViewModel>.Instance);
        var shell = new ShellViewModel(() => !aviso, hw, new SensorsViewModel(a => a()), battery: vm);
        shell.SelectedArea = shell.Areas.First(a => a.Title == "Hardware");
        shell.SelectedTab = shell.SelectedArea.Tabs.First(t => t.Title == "Bateria");
        var janela = new ShellView { Width = w, Height = h, DataContext = shell };
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.DataTemplates.Add(new FuncDataTemplate<BatteryViewModel>((_, _) => new BatteryView()));
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        janela.UpdateLayout();
        return (janela, janela.GetVisualDescendants().OfType<BatteryView>().Single());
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

    private static List<string> Textos(Visual v) => [.. v.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? "")];

    private static void Tela(BatteryViewModel vm, int w, int h, string? nome, Action<BatteryView> confere)
    {
        using var temp = new TempPaths();
        var (janela, view) = Shell(vm, w, h, temp);
        var rotulo = nome ?? $"{w}x{h}";
        confere(view);
        // O cartão termina no conteúdo e cabe na página: sem vazio dentro dele.
        var card = view.FindControl<ItemsControl>("Lista")!.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("rcard"));
        var raiz = view.FindControl<StackPanel>("Root")!;
        Assert.True(card.Bounds.Height < 520, $"{rotulo}: cartão alto demais ({card.Bounds.Height})");
        Assert.True(card.TranslatePoint(new Point(0, card.Bounds.Height), raiz)!.Value.Y <= raiz.Bounds.Height + 1, $"{rotulo}: cartão passa do fim");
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
    public Task Bateria_Cheia_NasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        void Confere(BatteryView view)
        {
            var t = Textos(view);
            Assert.Contains("Saudável", t);
            Assert.Contains("88", t);          // saúde: 100 menos 12 de desgaste
            Assert.Contains("76", t);
            Assert.Contains("312", t);
            Assert.Contains("ciclos", t);
            Assert.Contains("3h 20min", t);
            Assert.Contains("Descarregando", t);
            Assert.Contains("Na bateria", t);
            Assert.Contains("Tensão", t);
            Assert.DoesNotContain("sem leitura", t);
            Assert.True(view.FindControl<Button>("BtnAtualizar")!.IsEffectivelyEnabled);
            Assert.False(view.FindControl<Border>("SemBateria")!.IsVisible);
            Assert.Equal(12, view.FindControl<ItemsControl>("Lista")!.GetVisualDescendants().OfType<Border>().Count(b => b.Classes.Contains("r")));
        }
        Tela(Vm(Cheia()), 1920, 1040, "hardware-bateria-1920", Confere);
        Tela(Vm(Cheia()), 1366, 768, "hardware-bateria-1366", Confere);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Bateria_SemLeitura_NaoTravaEDizSemLeitura() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        void Confere(BatteryView view)
        {
            var t = Textos(view);
            Assert.Contains("Sem dados", t);
            Assert.True(t.Count(x => x == "sem leitura") >= 5, "os quadros sem número dizem sem leitura");
            Assert.Contains(t, x => x.Contains("não informou a capacidade"));
            Assert.False(view.FindControl<ItemsControl>("Lista")!.GetVisualDescendants().OfType<ItemsControl>().Any(i => i.Classes.Contains("rows") && i.IsEffectivelyVisible), "sem números, a lista da direita some");
        }
        Tela(Vm(SemLeitura()), 1920, 1040, "hardware-bateria-semleitura-1920", Confere);
        Tela(Vm(SemLeitura()), 1366, 768, null, Confere);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Bateria_NaTomada_NaoMostraAutonomia_EPluralDoCiclo() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        var r = Cheia() with { OnAc = true, Cycles = 1, Kind = "Atencao", Label = "ATENÇÃO" };
        using var temp = new TempPaths();
        var (janela, view) = Shell(Vm(r), 1920, 1040, temp);
        var t = Textos(view);
        Assert.Contains("Na tomada", t);
        Assert.Contains("na tomada, sem estimativa", t);
        Assert.Contains("ciclo", t);
        Assert.DoesNotContain("ciclos", t);
        Assert.Contains("Atenção", t);
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Bateria_PcDeMesa_MostraAviso() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        using var temp = new TempPaths();
        var (janela, view) = Shell(Vm(), 1920, 1040, temp);
        Assert.True(view.FindControl<Border>("SemBateria")!.IsEffectivelyVisible);
        Assert.Contains("Nenhuma bateria encontrada (PC de mesa).", Textos(view));
        janela.Close();
        Dispatcher.UIThread.RunJobs();
    }), TestContext.Current.CancellationToken);
}
