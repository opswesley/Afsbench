using Avalonia;
using Avalonia.Controls;

namespace AfsBench.App.Controls;

/// <summary>
/// Uma linha em colunas: a primeira com o peso <see cref="FirstWeight"/> e as outras com peso 1, como o
/// "grid-template-columns: 1.3fr 1fr 1fr" da grade padrões x passadas do modelo. Serve para qualquer número de colunas.
/// </summary>
public class WeightedRow : Panel
{
    public static readonly StyledProperty<double> FirstWeightProperty =
        AvaloniaProperty.Register<WeightedRow, double>(nameof(FirstWeight), 1.3);

    static WeightedRow()
    {
        AffectsMeasure<WeightedRow>(FirstWeightProperty);
    }

    public double FirstWeight { get => GetValue(FirstWeightProperty); set => SetValue(FirstWeightProperty, value); }

    private double Total => Children.Count == 0 ? 1 : FirstWeight + Children.Count - 1;

    private double Coluna(int i, double total) => total * (i == 0 ? FirstWeight : 1) / Total;

    protected override Size MeasureOverride(Size availableSize)
    {
        double largura = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, altura = 0, natural = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            var w = largura > 0 ? Coluna(i, largura) : double.PositiveInfinity;
            Children[i].Measure(new Size(w, availableSize.Height));
            altura = Math.Max(altura, Children[i].DesiredSize.Height);
            natural += Children[i].DesiredSize.Width;
        }
        return new Size(largura > 0 ? largura : natural, altura);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;
        for (var i = 0; i < Children.Count; i++)
        {
            var w = Coluna(i, finalSize.Width);
            Children[i].Arrange(new Rect(x, 0, w, finalSize.Height));
            x += w;
        }
        return finalSize;
    }
}
