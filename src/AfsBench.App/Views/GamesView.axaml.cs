using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AfsBench.App.Views;

/// <summary>
/// Jogos (Agora, Overlay e Histórico). Na aba Agora, em tela alta (1920x1040), a página tem exatamente a altura
/// visível: não rola e os quadros dividem o que sobra embaixo da faixa do jogo. Em tela baixa (1366) a página
/// inteira rola. As outras abas sempre rolam.
/// </summary>
public partial class GamesView : UserControl
{
    /// <summary>
    /// Altura mínima para a aba Agora caber sem rolar: a faixa do jogo, o aviso de gargalo e as 3 linhas de quadros
    /// (o de FPS com a linha no mínimo), e a coluna dos ajustes inteira. Medida no headless; em 1920x1040 o programa
    /// dá 843 à página (uns 790 com o aviso de administrador aberto): os dois cabem.
    /// </summary>
    internal const double FitFrom = 700;

    /// <summary>
    /// Altura mínima para o Histórico caber sem rolar a página: as gravações (até 300 de lista) e as partidas
    /// com umas 4 linhas. Abaixo disso a página rola e as tabelas ficam do tamanho que precisam.
    /// </summary>
    internal const double HistoryFitFrom = 680;

    public GamesView()
    {
        InitializeComponent();
        Gallery.SizeChanged += (_, e) => AjustarGaleria(e.NewSize.Width);
        Gallery.LayoutUpdated += (_, _) => AjustarGaleria(Gallery.Bounds.Width);
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
    }

    /// <summary>Largura mínima de um cartão de modelo; as colunas dividem a largura toda (sem sobra à direita).</summary>
    private const double ModelCardMin = 250;

    private void AjustarGaleria(double largura)
    {
        if (largura <= 0 || Gallery.GetVisualDescendants().OfType<WrapPanel>().FirstOrDefault() is not { } painel)
            return;
        // A galeria tem 12 de margem negativa à direita: o último cartão encosta na borda do cartão de fundo.
        var colunas = Math.Max(1, (int)(largura / ModelCardMin));
        var item = Math.Floor(largura / colunas * 10) / 10;
        if (double.IsNaN(painel.ItemWidth) || Math.Abs(painel.ItemWidth - item) > 0.05)
            painel.ItemWidth = item;
    }

    /// <summary>A aba Agora tem a altura da janela (não rola). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    /// <summary>O Histórico tem a altura da janela (as tabelas rolam por dentro). Existe para os testes.</summary>
    internal bool HistoryFitsHeight { get; private set; }

    private void Ajustar()
    {
        var altura = Math.Max(0, Scroll.Viewport.Height - NowRoot.Margin.Top - NowRoot.Margin.Bottom);
        var cabe = altura >= FitFrom;
        if (cabe != FitsHeight || (cabe && Math.Abs(NowRoot.Height - altura) > 0.5))
        {
            FitsHeight = cabe;
            NowRoot.Height = cabe ? altura : double.NaN;
        }
        NowRoot.MinHeight = cabe ? 0 : altura;

        var historicoCabe = altura >= HistoryFitFrom;
        if (historicoCabe != HistoryFitsHeight || (historicoCabe && Math.Abs(HistoryRoot.Height - altura) > 0.5))
        {
            HistoryFitsHeight = historicoCabe;
            HistoryRoot.Height = historicoCabe ? altura : double.NaN;
        }
        HistoryRoot.MinHeight = historicoCabe ? 0 : altura;
    }
}
