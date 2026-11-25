using Avalonia;
using Avalonia.Controls;

namespace AfsBench.App.Controls;

/// <summary>
/// Painel do seletor deslizante: cada filho fica centrado na posição At (0 = esquerda, 1 = direita) da largura,
/// como as paradas do modelo aprovado. A altura é a do filho mais alto.
/// </summary>
public class StopsPanel : Panel
{
    public static readonly AttachedProperty<double> AtProperty =
        AvaloniaProperty.RegisterAttached<StopsPanel, Control, double>("At");

    static StopsPanel() => AffectsParentArrange<StopsPanel>(AtProperty);

    public static double GetAt(Control c) => c.GetValue(AtProperty);
    public static void SetAt(Control c, double v) => c.SetValue(AtProperty, v);

    protected override Size MeasureOverride(Size availableSize)
    {
        double h = 0;
        foreach (var c in Children)
        {
            c.Measure(new Size(double.PositiveInfinity, availableSize.Height));
            h = Math.Max(h, c.DesiredSize.Height);
        }
        return new Size(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, h);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var c in Children)
        {
            var w = c.DesiredSize.Width;
            c.Arrange(new Rect(finalSize.Width * GetAt(c) - w / 2, 0, w, finalSize.Height));
        }
        return finalSize;
    }
}
