using Avalonia.Controls;

namespace AfsBench.App.Views;

public partial class NetworkView : UserControl
{
    /// <summary>
    /// Altura mínima da página: o veredito com os seis quadros e, embaixo, DNS e rota com espaço para a lista. Em 1920x1040
    /// o programa dá 843 à página (44 da barra de título, 61 da faixa da área e 92 do dock); abaixo disso (tela baixa, ou
    /// aviso de administrador aberto) a página rola.
    /// </summary>
    private const double MinPage = 760;

    public NetworkView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        // Poucos saltos esticam até o fim do cartão da rota (a nota logo abaixo); muitos rolam.
        ListaRota.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                ConteudoRota.MinHeight = ListaRota.Viewport.Height;
        };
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
}
