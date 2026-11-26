using Avalonia.Controls;

namespace AfsBench.App.Views;

public partial class OcGuideView : UserControl
{
    // Sem altura fixa: os quadros terminam no conteúdo (sem vazio dentro do cartão). Se o conteúdo passar da altura da
    // janela (tela baixa, aviso de administrador aberto, muitos passos), a página rola inteira.
    public OcGuideView() => InitializeComponent();

    /// <summary>A página cabe na janela sem rolar. Existe para os testes.</summary>
    internal bool FitsHeight => Scroll.Extent.Height <= Scroll.Viewport.Height + 0.5;
}
