using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>Uso por núcleo (modelo 1): uma barra por núcleo, em degradê da cor do tema até transparente.</summary>
public sealed class CoreBars : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty = AvaloniaProperty.Register<CoreBars, IReadOnlyList<double>?>(nameof(Values));
    public static readonly StyledProperty<Color> ColorProperty = AvaloniaProperty.Register<CoreBars, Color>(nameof(Color), Colors.MediumPurple);

    static CoreBars() => AffectsRender<CoreBars>(ValuesProperty, ColorProperty);

    public IReadOnlyList<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public Color Color { get => GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        if (Values is not { Count: > 0 } v)
            return;
        const double gap = 3;
        var w = (Bounds.Width - gap * (v.Count - 1)) / v.Count;
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = { new(Color, 0), new(Color.FromArgb(0, Color.R, Color.G, Color.B), 1) },
        };
        var top = new SolidColorBrush(Color);
        for (var i = 0; i < v.Count; i++)
        {
            var bh = Bounds.Height * Math.Clamp(v[i] / 100, 0.02, 1);
            var x = i * (w + gap);
            var y = Bounds.Height - bh;
            ctx.DrawRectangle(fill, null, new Rect(x, y, w, bh));
            ctx.DrawRectangle(top, null, new Rect(x, y, w, 2));
        }
    }
}
