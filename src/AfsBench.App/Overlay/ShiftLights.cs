using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>Luzes de troca de marcha (modelo carbono): 10 bolinhas verde, amarelo e vermelho, acesas conforme <see cref="Fraction"/>.</summary>
public sealed class ShiftLights : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<ShiftLights, double>(nameof(Fraction));

    private const int Count = 10;
    private const double Size = 16, Gap = 5;
    private static readonly IBrush Off = new SolidColorBrush(Color.Parse("#2A2A2A"));
    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#2CF58E"));
    private static readonly IBrush Yellow = new SolidColorBrush(Color.Parse("#FFCC3D"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#FF2A2A"));

    static ShiftLights() => AffectsRender<ShiftLights>(FractionProperty);

    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize) => new(Count * Size + (Count - 1) * Gap, Size);

    public override void Render(DrawingContext ctx)
    {
        var lit = (int)Math.Round(Math.Clamp(Fraction, 0, 1) * Count);
        for (var i = 0; i < Count; i++)
        {
            var brush = i >= lit ? Off : i < 3 ? Green : i < 6 ? Yellow : Red;
            var c = new Point(i * (Size + Gap) + Size / 2, Size / 2);
            ctx.DrawEllipse(brush, null, c, Size / 2, Size / 2);
        }
    }
}
