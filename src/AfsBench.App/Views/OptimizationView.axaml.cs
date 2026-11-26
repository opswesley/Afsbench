using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using AfsBench.App.ViewModels;

namespace AfsBench.App.Views;

public partial class OptimizationView : UserControl
{
    /// <summary>
    /// Altura mínima da página: o quadro grande, os ajustes com a memória embaixo e a placa de vídeo com a lista da
    /// inicialização. Em 1920x1040 o programa dá 843 à página (44 da barra de título, 61 da faixa da área e 92 do dock);
    /// abaixo disso (tela baixa, ou aviso de administrador aberto) a página rola.
    /// </summary>
    private const double MinPage = 820;

    private readonly DispatcherTimer memoryTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    public OptimizationView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        memoryTimer.Tick += (_, _) => (DataContext as OptimizationViewModel)?.RefreshMemory();
    }

    /// <summary>A página tem a altura da janela (não rola). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    private void Ajustar()
    {
        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        if (altura <= 0)
            return;
        FitsHeight = altura >= MinPage;
        var alvo = Math.Max(altura, MinPage);
        if (double.IsNaN(Root.Height) || Math.Abs(Root.Height - alvo) > 0.5)
            Root.Height = alvo;
    }

    // A barra da memória se atualiza sozinha enquanto a tela está aberta (só leitura).
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        (DataContext as OptimizationViewModel)?.RefreshMemory();
        memoryTimer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        memoryTimer.Stop();
        base.OnDetachedFromVisualTree(e);
    }
}
