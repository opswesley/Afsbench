using System.ComponentModel;
using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AfsBench.App.Views;

/// <summary>
/// Testes > Ao vivo. Em tela alta (1920x1040) a página tem exatamente a altura visível: não rola, a lista de testes
/// rola dentro do cartão dela e os 9 quadros dividem o que sobra, com o Parar sempre à vista. Em tela baixa (1366) a
/// página inteira rola. As etapas da barra do topo ficam com a largura da duração de cada uma.
/// </summary>
public partial class TestsView : UserControl
{
    /// <summary>
    /// Altura mínima para a página caber sem rolar: o topo, a faixa do limite e 3 linhas de quadros com a linha no mínimo
    /// (30) e a régua inteira. Medida no headless: abaixo de uns 710 o rodapé dos quadros de temperatura começa a ser
    /// cortado; 725 deixa uma folga. Em 1920x1040 o programa dá 843 à página (Shell: 44 da barra de título, 61 da faixa
    /// do título com as abas e 92 do dock) e uns 790 com o aviso de administrador aberto: os dois cabem.
    /// </summary>
    private const double FitFrom = 725;

    private TestsViewModel? vm;

    public TestsView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
    }

    /// <summary>A página tem a altura da janela (não rola; a lista rola dentro do cartão). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    /// <summary>Quantas etapas a tela está escutando agora (0 fora da tela). Existe para os testes.</summary>
    internal int StageListeners { get; private set; }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
            Escutar(DataContext as TestsViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Escutar(DataContext as TestsViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Escutar(null);
        base.OnDetachedFromVisualTree(e);
    }

    // Só escuta as etapas enquanto a tela está aberta, para o ViewModel (que vive o programa todo) não prender a tela.
    private void Escutar(TestsViewModel? novo)
    {
        if (vm is not null)
            foreach (var s in vm.Stages)
                s.PropertyChanged -= AoMudarEtapa;
        StageListeners = 0;
        vm = novo;
        if (vm is null)
            return;
        foreach (var s in vm.Stages)
        {
            s.PropertyChanged += AoMudarEtapa;
            StageListeners++;
        }
        Larguras();
    }

    private void AoMudarEtapa(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StageItem.Weight))
            Larguras();
    }

    private void Larguras()
    {
        if (vm is null)
            return;
        for (var i = 0; i < vm.Stages.Count && i < StageBars.ColumnDefinitions.Count; i++)
        {
            var w = new GridLength(Math.Max(vm.Stages[i].Weight, 1), GridUnitType.Star);
            StageBars.ColumnDefinitions[i].Width = w;
            StageLabels.ColumnDefinitions[i].Width = w;
        }
    }

    private void Ajustar()
    {
        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        var cabe = altura >= FitFrom;
        if (cabe != FitsHeight || (cabe && Math.Abs(Root.Height - altura) > 0.5))
        {
            FitsHeight = cabe;
            Root.Height = cabe ? altura : double.NaN;
        }
        Root.MinHeight = cabe ? 0 : altura;
    }
}
