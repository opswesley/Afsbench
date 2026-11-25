using Avalonia;
using Avalonia.Controls;

namespace AfsBench.App.Views;

/// <summary>
/// Hardware > Placa de vídeo. Em tela larga (1920) a página tem exatamente a altura visível: não rola, a ficha rola
/// dentro do cartão dela, o gráfico do consumo fica com o que sobra e os botões Aplicar e Voltar ao padrão ficam sempre
/// à vista. Em tela estreita (1366) a coluna da ficha encolhe, os 6 quadros ao vivo ficam em 2 linhas de 3 e a página
/// inteira rola.
/// </summary>
public partial class GpuView : UserControl
{
    /// <summary>Largura da coluna da ficha no modelo (1920).</summary>
    private const double HeroWidth = 600;

    /// <summary>A partir desta largura a página é "larga" (ficha com 600).</summary>
    private const double WideFrom = 1700;

    /// <summary>
    /// Altura mínima para a página caber sem rolar: os quadros, os perfis, o gráfico com o mínimo dele e os botões. Em
    /// 1920x1040 o programa dá 843 à página (Shell: 44 da barra de título, 61 da faixa do título com as abas e 92 do dock).
    /// </summary>
    private const double FitFrom = 780;

    public GpuView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        Root.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
                Ajustar();
        };
    }

    /// <summary>Quantos quadros ao vivo por linha agora (6 ou 3). Existe para os testes.</summary>
    internal int LiveColumns { get; private set; } = 6;

    /// <summary>A página tem a altura da janela (não rola; a ficha rola dentro do cartão). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    private void Ajustar()
    {
        var largura = Root.Bounds.Width;
        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        if (largura <= 0)
            return;

        var cabe = largura >= WideFrom && altura >= FitFrom;
        if (cabe != FitsHeight || (cabe && Math.Abs(Root.Height - altura) > 0.5))
        {
            FitsHeight = cabe;
            Root.Height = cabe ? altura : double.NaN;
        }
        Root.MinHeight = cabe ? 0 : altura;

        var ficha = largura >= WideFrom ? HeroWidth : Math.Clamp(largura * 0.33, 380, HeroWidth);
        if (Math.Abs(Root.ColumnDefinitions[0].Width.Value - ficha) > 0.5)
            Root.ColumnDefinitions[0].Width = new GridLength(ficha);
        var direita = largura - ficha - Root.ColumnSpacing;
        var colunas = direita >= 1100 ? 6 : 3;
        if (colunas == LiveColumns)
            return;
        LiveColumns = colunas;
        Live.ColumnDefinitions = new ColumnDefinitions(string.Join(",", Enumerable.Repeat("*", colunas)));
        Live.RowDefinitions = new RowDefinitions(colunas == 6 ? "Auto" : "Auto,Auto");
        for (var i = 0; i < Live.Children.Count; i++)
        {
            Grid.SetColumn(Live.Children[i], i % colunas);
            Grid.SetRow(Live.Children[i], i / colunas);
        }
    }
}
