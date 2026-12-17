using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AfsBench.App.Controls;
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

    /// <summary>Altura mínima das listas que rolam (programas e inicialização) quando o texto dos quadros aperta o espaço.</summary>
    private const double MinLista = 120;

    private readonly DispatcherTimer memoryTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    public OptimizationView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        // O texto muda de tamanho com a letra do Windows e com a largura da janela: a cada layout confere se os quadros cabem.
        LayoutUpdated += (_, _) => Ajustar();
        memoryTimer.Tick += (_, _) => (DataContext as OptimizationViewModel)?.RefreshMemory();
    }

    /// <summary>A página tem a altura da janela (não rola). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    /// <summary>A altura que a página precisa para nenhuma frase ser cortada, com o texto como está agora.</summary>
    internal double AlturaPedida { get; private set; }

    private void Ajustar()
    {
        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        if (altura <= 0)
            return;
        var minimo = Math.Max(MinPage, Pedida());
        AlturaPedida = minimo;
        FitsHeight = altura >= minimo;
        var alvo = Math.Max(altura, minimo);
        if (double.IsNaN(Root.Height) || Math.Abs(Root.Height - alvo) > 0.5)
            Root.Height = alvo;
    }

    /// <summary>
    /// O quadro grande mais a maior das três colunas, cada uma com o texto na altura que pede (as listas que rolam entram
    /// com <see cref="MinLista"/>). Lê o tamanho pedido pelos filhos, que não depende da altura da página.
    /// </summary>
    private double Pedida()
    {
        var gap = Quadros.Margin.Top + Root.RowSpacing;
        var col1 = 0.0;
        var linhas = Ajustes.GetVisualDescendants().OfType<GrowRowsPanel>().FirstOrDefault();
        if (linhas is not null)
        {
            col1 = CartaoAjustes.Padding.Top + CartaoAjustes.Padding.Bottom + CabAjustes.DesiredSize.Height + 10 + linhas.NaturalHeight;
            if (Memoria.IsVisible)
                col1 += 14 + Memoria.DesiredSize.Height;
        }
        var col2 = PedidaDoQuadro(CartaoFechar, MioloFechar);
        var col3 = 0.0;
        if (Hags.IsVisible)
            col3 += Hags.DesiredSize.Height + 14;
        if (Inicio.IsVisible)
            col3 += PedidaDoQuadro(Inicio, MioloInicio);
        return Big.DesiredSize.Height + gap + Math.Max(col1, Math.Max(col2, col3));
    }

    /// <summary>Um quadro com listas: o que não rola pede o tamanho do texto, e a lista que rola, o mínimo.</summary>
    private static double PedidaDoQuadro(Border cartao, Grid miolo)
    {
        var total = cartao.Padding.Top + cartao.Padding.Bottom + miolo.RowSpacing * (miolo.RowDefinitions.Count - 1);
        foreach (var filho in miolo.Children)
            total += miolo.RowDefinitions[Grid.GetRow(filho)].Height.IsStar ? MinLista : filho.DesiredSize.Height;
        return total;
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
