using AfsBench.Core.Games;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace AfsBench.App.Overlay;

/// <summary>
/// Placa de vídeo desenhada (mesmo desenho do mockup aprovado: carenagem prateada, duas ventoinhas de 9 pás,
/// contatos dourados). As ventoinhas giram com inércia até <see cref="TargetRpm"/>; no máximo 12 quadros por
/// segundo, e só redesenha enquanto alguma ventoinha se mexe e a janela está visível. Com <see cref="Animated"/>
/// desligado (modo leve) ou a placa em 0 RPM, não há timer nem redesenho.
/// </summary>
public sealed class GpuCard : Control
{
    public static readonly StyledProperty<double> TargetRpmProperty = AvaloniaProperty.Register<GpuCard, double>(nameof(TargetRpm));
    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<GpuCard, IBrush?>(nameof(Accent));

    private const double ViewWidth = 250, ViewHeight = 140;
    // 12 quadros por segundo bastam para a ventoinha do overlay (antes 30): cada quadro redesenha a janela transparente.
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(83);
    private static readonly TimeSpan IdleInterval = TimeSpan.FromMilliseconds(500);

    private static readonly Geometry Bracket = Geometry.Parse("M6 12 H18 V128 H12 L6 134 Z");
    private static readonly Geometry Shroud = Geometry.Parse("M20 10 H222 L242 26 V112 L228 126 H20 Z");
    private static readonly Geometry ShroudInner = Geometry.Parse("M26 16 H218 L234 29 V109 L223 120 H26 Z");
    private static readonly Geometry Blades = BuildBlades();
    private static readonly Geometry Pins = BuildPins();

    private static readonly IBrush Silver = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = { new(Color.Parse("#E9EBF0"), 0), new(Color.Parse("#A7ABB5"), .35), new(Color.Parse("#D7DAE1"), .6), new(Color.Parse("#6D717B"), 1) },
    };
    private static readonly IBrush Dark = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new(Color.Parse("#22242B"), 0), new(Color.Parse("#0B0C10"), 1) },
    };
    private static readonly IBrush Blade = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = { new(Color.Parse("#3A3D47"), 0), new(Color.Parse("#15161B"), 1) },
    };
    private static readonly IBrush Hub = new RadialGradientBrush
    {
        GradientStops = { new(Color.Parse("#F1F2F5"), 0), new(Color.Parse("#B9BCC5"), .7), new(Color.Parse("#7C808A"), 1) },
    };
    private static readonly IBrush BracketFill = new SolidColorBrush(Color.Parse("#9AA0AA"));
    private static readonly IBrush Slot = new SolidColorBrush(Color.Parse("#14151A"));
    private static readonly IBrush FanHole = new SolidColorBrush(Color.Parse("#07080A"));
    private static readonly IBrush Gold = new SolidColorBrush(Color.Parse("#C9A24A"));
    private static readonly IPen BladeEdge = new Pen(new SolidColorBrush(Color.Parse("#4A4E5A")), .8);
    private static readonly IPen HubEdge = new Pen(new SolidColorBrush(Color.Parse("#5B5F6A")), 1);
    private static readonly IPen FanRim = new Pen(Silver, 3.5);
    private static readonly IPen PinPen = new Pen(new SolidColorBrush(Color.Parse("#7A5F22")), 1);

    private readonly FanAnimator fans = new();
    private readonly DispatcherTimer timer;
    private DateTime last = DateTime.UtcNow;

    public GpuCard()
    {
        timer = new DispatcherTimer(FrameInterval, DispatcherPriority.Render, (_, _) => Tick());
        AttachedToVisualTree += (_, _) => { last = DateTime.UtcNow; attached = true; UpdateTimer(); };
        DetachedFromVisualTree += (_, _) => { attached = false; UpdateTimer(); };
    }

    private bool attached;

    /// <summary>Se o timer das ventoinhas está ligado agora (existe para os testes).</summary>
    internal bool Animating => timer.IsEnabled;

    /// <summary>
    /// Liga o timer só quando algo se mexe: na tela, animação permitida e (alvo de giro ou ventoinha ainda parando).
    /// Parada de vez (0 RPM) ou modo leve: nenhum timer, nenhum redesenho.
    /// </summary>
    private void UpdateTimer()
    {
        var needed = attached && Animated && (TargetRpm != 0 || !fans.Stopped);
        if (needed && !timer.IsEnabled)
        {
            last = DateTime.UtcNow;
            timer.Start();
        }
        else if (!needed && timer.IsEnabled)
            timer.Stop();
    }

    /// <summary>false (modo leve): as ventoinhas ficam paradas e o desenho só muda quando o texto ao lado muda.</summary>
    public static readonly StyledProperty<bool> AnimatedProperty = AvaloniaProperty.Register<GpuCard, bool>(nameof(Animated), true);

    public bool Animated
    {
        get => GetValue(AnimatedProperty);
        set => SetValue(AnimatedProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TargetRpmProperty || change.Property == AnimatedProperty)
        {
            if (change.Property == AnimatedProperty && change.NewValue is false)
            {
                fans.Reset();
                InvalidateVisual();
            }
            UpdateTimer();
        }
        else if (change.Property == AccentProperty)
            InvalidateVisual();
    }

    public double TargetRpm
    {
        get => GetValue(TargetRpmProperty);
        set => SetValue(TargetRpmProperty, value);
    }

    private static readonly int[] SlotRows = [30, 48, 66];
    private (IBrush? Brush, IPen Stripe, IPen Ring, IPen Mark) pens;

    /// <summary>Canetas na cor do tema, refeitas só quando a cor muda (não a cada quadro).</summary>
    private (IBrush? Brush, IPen Stripe, IPen Ring, IPen Mark) AccentPens()
    {
        var brush = Accent ?? Brushes.MediumPurple;
        if (!ReferenceEquals(pens.Brush, brush))
            pens = (brush, new Pen(brush, 3, lineCap: PenLineCap.Round), new Pen(brush, 1.5), new Pen(brush, 2));
        return pens;
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    private void Tick()
    {
        var now = DateTime.UtcNow;
        var dt = (now - last).TotalSeconds;
        last = now;
        // Janela escondida ou minimizada: quase parado (meio segundo) e sem redesenhar.
        var visible = TopLevel.GetTopLevel(this) is { IsVisible: true } top && IsEffectivelyVisible
                      && top is not Window { WindowState: WindowState.Minimized };
        timer.Interval = visible ? FrameInterval : IdleInterval;
        if (!visible)
            return;
        var before = fans.Angle;
        fans.Step(dt, TargetRpm);
        if (fans.Angle != before)
            InvalidateVisual();
        // Ventoinha parou de vez (0 RPM): desliga o timer; ele volta quando o alvo de giro mudar.
        UpdateTimer();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var w = double.IsFinite(availableSize.Width) ? availableSize.Width : 190;
        return new Size(w, w * ViewHeight / ViewWidth);
    }

    public override void Render(DrawingContext ctx)
    {
        var scale = Math.Min(Bounds.Width / ViewWidth, Bounds.Height / ViewHeight);
        using var _ = ctx.PushTransform(Matrix.CreateScale(scale, scale));

        ctx.DrawGeometry(BracketFill, null, Bracket);
        foreach (var y in SlotRows)
            ctx.DrawRectangle(Slot, null, new Rect(9, y, 6, 12), 1, 1);
        ctx.DrawGeometry(Silver, null, Shroud);
        ctx.DrawGeometry(Dark, null, ShroudInner);
        var accentPen = AccentPens().Stripe;
        ctx.DrawLine(accentPen, new Point(232, 40), new Point(232, 96));
        DrawFan(ctx, new Point(77, 68), accentPen);
        DrawFan(ctx, new Point(178, 68), accentPen);
        ctx.DrawRectangle(Gold, null, new Rect(56, 126, 120, 8));
        ctx.DrawGeometry(null, PinPen, Pins);
    }

    private void DrawFan(DrawingContext ctx, Point c, IPen accentPen)
    {
        ctx.DrawEllipse(FanHole, null, c, 48, 48);
        using (ctx.PushTransform(Matrix.CreateRotation(fans.Angle * Math.PI / 180) * Matrix.CreateTranslation(c.X, c.Y)))
        {
            ctx.DrawGeometry(Blade, BladeEdge, Blades);
            ctx.DrawEllipse(Hub, HubEdge, new Point(0, 0), 15, 15);
            ctx.DrawEllipse(null, AccentPens().Ring, new Point(0, 0), 10, 10);
            ctx.DrawLine(AccentPens().Mark, new Point(-5, 0), new Point(5, 0));
        }
        ctx.DrawEllipse(null, FanRim, c, 48, 48);
    }

    /// <summary>9 pás em volta de (0,0), cada uma girada 40 graus.</summary>
    private static Geometry BuildBlades()
    {
        var group = new GeometryGroup();
        for (var i = 0; i < 9; i++)
        {
            var blade = Geometry.Parse("M6 -12 C 16 -36, 40 -40, 47 -16 C 38 -20, 26 -14, 14 -2 Z");
            blade.Transform = new RotateTransform(i * 40, 0, 0);
            group.Children.Add(blade);
        }
        return group;
    }

    private static Geometry BuildPins()
    {
        var d = string.Concat(Enumerable.Range(0, 19).Select(i => $"M{62 + i * 6} 126 V134 "));
        return Geometry.Parse(d);
    }
}
