using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>Barra reta de nível dos modelos de marca (GeForce, Radeon): trilho escuro e preenchimento liso, sem cantos redondos.</summary>
public sealed class R2BBarra : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<R2BBarra, double>(nameof(Value));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<R2BBarra, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<R2BBarra, IBrush?>(nameof(Track));

    static R2BBarra() => AffectsRender<R2BBarra>(ValueProperty, FillProperty, TrackProperty);

    /// <summary>Fração de 0 a 1.</summary>
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (Track is not null) context.DrawRectangle(Track, null, new Rect(Bounds.Size));
        double v = double.IsFinite(Value) ? Math.Clamp(Value, 0, 1) : 0;
        double w = v * Bounds.Width;
        if (w < 1 || Fill is null) return;
        context.DrawRectangle(Fill, null, new Rect(0, 0, w, Bounds.Height));
    }
}

/// <summary>Uma barrinha por núcleo do processador (0 a 100 %), com degradê vertical de Top para Bottom.</summary>
public sealed class R2BNucleos : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty = AvaloniaProperty.Register<R2BNucleos, IReadOnlyList<double>?>(nameof(Values));
    public static readonly StyledProperty<Color> TopProperty = AvaloniaProperty.Register<R2BNucleos, Color>(nameof(Top), Colors.White);
    public static readonly StyledProperty<Color> BottomProperty = AvaloniaProperty.Register<R2BNucleos, Color>(nameof(Bottom), Colors.Gray);

    static R2BNucleos() => AffectsRender<R2BNucleos>(ValuesProperty, TopProperty, BottomProperty);

    public IReadOnlyList<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public Color Top { get => GetValue(TopProperty); set => SetValue(TopProperty, value); }
    public Color Bottom { get => GetValue(BottomProperty); set => SetValue(BottomProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (Values is not { Count: > 0 } v || Bounds.Width < 1 || Bounds.Height < 1) return;
        const double vao = 3;
        double w = Math.Max(1, (Bounds.Width - vao * (v.Count - 1)) / v.Count);
        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops = [new GradientStop(Top, 0), new GradientStop(Bottom, 1)],
        };
        for (int i = 0; i < v.Count; i++)
        {
            double x = double.IsFinite(v[i]) ? v[i] : 0;
            double h = Bounds.Height * Math.Clamp(x / 100, 0.04, 1);
            context.DrawRectangle(fill, null, new Rect(i * (w + vao), Bounds.Height - h, w, h));
        }
    }
}

/// <summary>Decorador que corta os cantos (estilo "chanfro") do que tem dentro; o tamanho de cada corte é em pixels.</summary>
public sealed class R2BCortado : Decorator
{
    public static readonly StyledProperty<double> CortaSupEsqProperty = AvaloniaProperty.Register<R2BCortado, double>(nameof(CortaSupEsq));
    public static readonly StyledProperty<double> CortaSupDirProperty = AvaloniaProperty.Register<R2BCortado, double>(nameof(CortaSupDir));
    public static readonly StyledProperty<double> CortaInfDirProperty = AvaloniaProperty.Register<R2BCortado, double>(nameof(CortaInfDir));
    public static readonly StyledProperty<double> CortaInfEsqProperty = AvaloniaProperty.Register<R2BCortado, double>(nameof(CortaInfEsq));

    static R2BCortado() => AffectsArrange<R2BCortado>(CortaSupEsqProperty, CortaSupDirProperty, CortaInfDirProperty, CortaInfEsqProperty);

    public double CortaSupEsq { get => GetValue(CortaSupEsqProperty); set => SetValue(CortaSupEsqProperty, value); }
    public double CortaSupDir { get => GetValue(CortaSupDirProperty); set => SetValue(CortaSupDirProperty, value); }
    public double CortaInfDir { get => GetValue(CortaInfDirProperty); set => SetValue(CortaInfDirProperty, value); }
    public double CortaInfEsq { get => GetValue(CortaInfEsqProperty); set => SetValue(CortaInfEsqProperty, value); }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var tam = base.ArrangeOverride(finalSize);
        double w = tam.Width, h = tam.Height;
        double se = Math.Min(CortaSupEsq, Math.Min(w, h)), sd = Math.Min(CortaSupDir, Math.Min(w, h));
        double id = Math.Min(CortaInfDir, Math.Min(w, h)), ie = Math.Min(CortaInfEsq, Math.Min(w, h));
        Clip = new PolylineGeometry(
        [
            new Point(se, 0), new Point(w - sd, 0), new Point(w, sd), new Point(w, h - id),
            new Point(w - id, h), new Point(ie, h), new Point(0, h - ie), new Point(0, se),
        ], true);
        return tam;
    }
}

/// <summary>Pincéis lisos reaproveitados pelos modelos de marca (imutáveis, valem em qualquer thread).</summary>
internal static class R2BCores
{
    public static readonly IBrush TrilhoVerde = new ImmutableSolidColorBrush(Color.Parse("#27301F"));
    public static readonly IBrush Verde = new ImmutableSolidColorBrush(Color.Parse("#76B900"));
    public static readonly IBrush TrilhoVermelho = new ImmutableSolidColorBrush(Color.Parse("#2A1C1E"));
    public static readonly IBrush Vermelho = new ImmutableSolidColorBrush(Color.Parse("#ED1C24"));
}
