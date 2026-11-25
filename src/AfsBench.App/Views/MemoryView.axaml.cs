using System.ComponentModel;
using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AfsBench.App.Views;

/// <summary>
/// Testes > Memória RAM. Em tela alta (1920x1040) a página tem exatamente a altura visível: não rola, os 6 quadros
/// dividem o que sobra e o Parar fica sempre à vista. Em tela baixa (1366) a página inteira rola.
/// </summary>
public partial class MemoryView : UserControl
{
    /// <summary>
    /// Altura mínima da página para caber sem rolar, com até 4 slots. Manda o que precisar mais: o cartão dos pentes
    /// (com o desenho no mínimo de 160) ou a direita (o topo, os 6 quadros e a grade padrões x passadas no mínimo dela).
    /// Cada slot a mais pede mais 56. Em 1920x1040 o programa dá 843 à página e uns 790 com o aviso de administrador
    /// aberto: os dois cabem. A sobra vai para o desenho dos pentes e para a grade.
    /// </summary>
    private const double FitFrom = 760;
    private const double PerExtraSlot = 56;

    /// <summary>
    /// Abaixo desta largura a célula da grade mostra só a forma curta ("sem erro", "40%", "falta"): o ícone, o texto
    /// longo, a barra e o tamanho precisam de uns 200.
    /// </summary>
    internal const double WideCell = 200;

    private MemoryViewModel? vm;

    public MemoryView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        MatrixRows.SizeChanged += (_, _) => Celulas();
    }

    /// <summary>As células da grade estão na forma curta. Existe para os testes.</summary>
    internal bool NarrowCells => MatrixRows.Classes.Contains("narrow");

    private void Celulas()
    {
        var passadas = vm?.Matrix.Count > 0 ? vm.Matrix[0].Cells.Count : 3;
        var largura = MatrixRows.Bounds.Width / (1.3 + passadas) - 10;
        MatrixRows.Classes.Set("narrow", largura > 0 && largura < WideCell);
    }

    /// <summary>A página tem a altura da janela (não rola). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    /// <summary>A tela está escutando o ViewModel (só enquanto aberta). Existe para os testes.</summary>
    internal bool Listening => vm is not null;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
            Escutar(DataContext as MemoryViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Escutar(DataContext as MemoryViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Escutar(null);
        base.OnDetachedFromVisualTree(e);
    }

    // Só escuta a lista de slots enquanto a tela está aberta, para o ViewModel (que vive o programa todo) não prender a tela.
    private void Escutar(MemoryViewModel? novo)
    {
        if (vm is not null)
            vm.PropertyChanged -= AoMudar;
        vm = novo;
        if (vm is not null)
            vm.PropertyChanged += AoMudar;
        Ajustar();
        Celulas();
    }

    private void AoMudar(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MemoryViewModel.Slots))
            Ajustar();
        else if (e.PropertyName == nameof(MemoryViewModel.Matrix))
            Celulas();
    }

    private void Ajustar()
    {
        var slots = vm?.Slots.Count ?? 0;
        var precisa = FitFrom + Math.Max(0, slots - 4) * PerExtraSlot;
        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        var cabe = altura >= precisa;
        if (cabe != FitsHeight || (cabe && Math.Abs(Root.Height - altura) > 0.5))
        {
            FitsHeight = cabe;
            Root.Height = cabe ? altura : double.NaN;
        }
        Root.MinHeight = cabe ? 0 : altura;
    }
}
