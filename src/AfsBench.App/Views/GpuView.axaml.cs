using Avalonia;
using Avalonia.Controls;

namespace AfsBench.App.Views;

/// <summary>
/// Hardware > Placa de vídeo. A página segue a altura visível, para o gráfico do consumo esticar até embaixo. Em tela
/// estreita (1366) a coluna da ficha encolhe e os 6 quadros ao vivo ficam em 2 linhas de 3, para nada ser cortado.
/// </summary>
public partial class GpuView : UserControl
{
    /// <summary>Largura da coluna da ficha no modelo (1920).</summary>
    private const double HeroWidth = 600;

    public GpuView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Root.MinHeight = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        };
        Root.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged)
                Ajustar(e.NewSize.Width);
        };
    }

    /// <summary>Quantos quadros ao vivo por linha agora (6 ou 3). Existe para os testes.</summary>
    internal int LiveColumns { get; private set; } = 6;

    private void Ajustar(double largura)
    {
        var ficha = largura >= 1700 ? HeroWidth : Math.Clamp(largura * 0.33, 380, HeroWidth);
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
