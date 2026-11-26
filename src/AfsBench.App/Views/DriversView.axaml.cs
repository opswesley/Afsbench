using Avalonia.Controls;

namespace AfsBench.App.Views;

public partial class DriversView : UserControl
{
    /// <summary>
    /// Altura mínima da página: o driver de vídeo em destaque (uns 215), os três quadros (uns 310) e a lista dos instalados com
    /// o cabeçalho e umas cinco linhas. Em 1920x1040 o programa dá 843 à página; abaixo disso (tela baixa, ou aviso de
    /// administrador aberto) a página rola.
    /// </summary>
    private const double MinPage = 725;

    public DriversView()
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
        Hero.PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty)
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
        // A faixa de resposta (quando aparece) e as placas extras tiram altura da lista: somam ao mínimo.
        var minimo = MinPage + (Aviso.IsVisible ? Aviso.Bounds.Height + Root.RowSpacing : 0) + Math.Max(0, Hero.Bounds.Height - 215);
        FitsHeight = altura >= minimo;
        var alvo = Math.Max(altura, minimo);
        if (double.IsNaN(Root.Height) || Math.Abs(Root.Height - alvo) > 0.5)
            Root.Height = alvo;
    }
}
