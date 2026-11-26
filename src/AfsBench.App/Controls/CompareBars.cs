using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Controls;

/// <summary>
/// As duas barrinhas de uma linha de Resultados (o ".bars" do modelo): em cima a situação A, embaixo a B, cada uma
/// com o tamanho do número dela em relação ao maior dos dois (0 a 1). Altura 8, canto redondo, 4 entre elas.
/// </summary>
public sealed class CompareBars : Control
{
    public static readonly StyledProperty<double> LeftProperty = AvaloniaProperty.Register<CompareBars, double>(nameof(Left));
    public static readonly StyledProperty<double> RightProperty = AvaloniaProperty.Register<CompareBars, double>(nameof(Right));
    public static readonly StyledProperty<IBrush?> LeftBrushProperty = AvaloniaProperty.Register<CompareBars, IBrush?>(nameof(LeftBrush));
    public static readonly StyledProperty<IBrush?> RightBrushProperty = AvaloniaProperty.Register<CompareBars, IBrush?>(nameof(RightBrush));

    private const double Bar = 8;
    private const double Gap = 4;

    static CompareBars() => AffectsRender<CompareBars>(LeftProperty, RightProperty, LeftBrushProperty, RightBrushProperty);

    public double Left { get => GetValue(LeftProperty); set => SetValue(LeftProperty, value); }
    public double Right { get => GetValue(RightProperty); set => SetValue(RightProperty, value); }
    public IBrush? LeftBrush { get => GetValue(LeftBrushProperty); set => SetValue(LeftBrushProperty, value); }
    public IBrush? RightBrush { get => GetValue(RightBrushProperty); set => SetValue(RightBrushProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(0, Bar * 2 + Gap);

    public override void Render(DrawingContext context)
    {
        var top = (Bounds.Height - (Bar * 2 + Gap)) / 2;
        Draw(context, Left, LeftBrush, top);
        Draw(context, Right, RightBrush, top + Bar + Gap);
    }

    private void Draw(DrawingContext context, double fraction, IBrush? brush, double y)
    {
        var w = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) * Bounds.Width : 0;
        if (brush is null || w < 0.5)
            return;
        context.DrawRectangle(brush, null, new RoundedRect(new Rect(0, y, Math.Max(w, Bar), Bar), Bar / 2));
    }
}
