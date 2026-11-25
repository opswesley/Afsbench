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
    /// Altura da página em que tudo cabe com o desenho dos pentes no tamanho do modelo (230), com até 4 slots: o
    /// cartão dos pentes inteiro (o desenho, os slots, o total, o último teste e a frase do fim). Cada slot a mais pede
    /// mais 56. Com menos altura o desenho encolhe até 160; abaixo disso a página rola. Em 1920x1040 o programa dá 843 à
    /// página (o desenho fica com 230) e uns 790 com o aviso de administrador aberto (o desenho encolhe um pouco).
    /// </summary>
    private const double FullFrom = 800;
    private const double PerExtraSlot = 56;
    private const double ArtMax = 230;
    private const double ArtMin = 160;

    private MemoryViewModel? vm;

    public MemoryView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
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
    }

    private void AoMudar(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MemoryViewModel.Slots))
            Ajustar();
    }

    private void Ajustar()
    {
        var slots = vm?.Slots.Count ?? 0;
        var cheio = FullFrom + Math.Max(0, slots - 4) * PerExtraSlot;
        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        var cabe = altura >= cheio - (ArtMax - ArtMin);
        var desenho = cabe ? Math.Clamp(ArtMax - (cheio - altura), ArtMin, ArtMax) : ArtMax;
        if (Math.Abs(Art.Height - desenho) > 0.5)
            Art.Height = desenho;
        if (cabe != FitsHeight || (cabe && Math.Abs(Root.Height - altura) > 0.5))
        {
            FitsHeight = cabe;
            Root.Height = cabe ? altura : double.NaN;
        }
        Root.MinHeight = cabe ? 0 : altura;
    }
}
