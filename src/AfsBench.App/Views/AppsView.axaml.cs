using Avalonia.Controls;

namespace AfsBench.App.Views;

public partial class AppsView : UserControl
{
    /// <summary>
    /// Altura mínima da página: a barra de abas, as cinco colunas (a mais cheia tem uns 650) e a faixa do driver. Em 1920x1040
    /// o programa dá 843 à página; abaixo disso (tela baixa, ou aviso de administrador aberto) a página rola.
    /// </summary>
    private const double MinPage = 800;

    public AppsView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        Aviso.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty || e.Property == BoundsProperty)
                Ajustar();
        };
    }

    /// <summary>A página tem a altura da janela (não rola). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    private void Ajustar()
    {
        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        if (altura <= 0)
            return;
        // O aviso do winget (quando aparece) tira altura das colunas: soma ao mínimo.
        var minimo = MinPage + (Aviso.IsVisible ? Aviso.Bounds.Height + Root.RowSpacing : 0);
        FitsHeight = altura >= minimo;
        var alvo = Math.Max(altura, minimo);
        if (double.IsNaN(Root.Height) || Math.Abs(Root.Height - alvo) > 0.5)
            Root.Height = alvo;
    }
}
