using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>Barra de uso da Placa e processador: trilho claro e preenchimento com o degradê da coluna (Fill).</summary>
public sealed class PlacaCpuBar : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<PlacaCpuBar, double>(nameof(Value));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<PlacaCpuBar, IBrush?>(nameof(Fill));

    private static readonly IBrush Trilho = new ImmutableSolidColorBrush(Colors.White, 0.13);

    static PlacaCpuBar() => AffectsRender<PlacaCpuBar>(ValueProperty, FillProperty);

    /// <summary>Fração de 0 a 1.</summary>
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }

    public override void Render(DrawingContext context)
    {
        double raio = Bounds.Height / 2;
        context.DrawRectangle(Trilho, null, new Rect(Bounds.Size), raio, raio);
        double v = double.IsFinite(Value) ? Math.Clamp(Value, 0, 1) : 0;
        double w = v * Bounds.Width;
        if (w < 1 || Fill is null) return;
        context.DrawRectangle(Fill, null, new Rect(0, 0, w, Bounds.Height), raio, raio);
    }
}
