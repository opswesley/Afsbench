using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>
/// Fundo com formato próprio que acompanha o tamanho do conteúdo (um Path esticado mede pelo desenho e
/// deixa o painel enorme). Com <see cref="Cut"/> desenha cantos cortados (superior esquerdo e inferior direito);
/// sem ele, estica <see cref="Data"/> para ocupar o espaço.
/// </summary>
public sealed class ShapeDecorator : Decorator
{
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<ShapeDecorator, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<ShapeDecorator, IBrush?>(nameof(Stroke));
    public static readonly StyledProperty<double> StrokeThicknessProperty = AvaloniaProperty.Register<ShapeDecorator, double>(nameof(StrokeThickness), 2);
    public static readonly StyledProperty<double> CutProperty = AvaloniaProperty.Register<ShapeDecorator, double>(nameof(Cut));
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<ShapeDecorator, Geometry?>(nameof(Data));

    static ShapeDecorator() => AffectsRender<ShapeDecorator>(FillProperty, StrokeProperty, StrokeThicknessProperty, CutProperty, DataProperty);

    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public double StrokeThickness { get => GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public double Cut { get => GetValue(CutProperty); set => SetValue(CutProperty, value); }
    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 0 || h <= 0)
            return;
        var pen = Stroke is null ? null : new Pen(Stroke, StrokeThickness);
        if (Cut > 0)
        {
            var c = Math.Min(Cut, Math.Min(w, h) / 2);
            var half = StrokeThickness / 2;
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(c, half), true);
                g.LineTo(new Point(w - half, half));
                g.LineTo(new Point(w - half, h - c));
                g.LineTo(new Point(w - c, h - half));
                g.LineTo(new Point(half, h - half));
                g.LineTo(new Point(half, c));
                g.EndFigure(true);
            }
            ctx.DrawGeometry(Fill, pen, geo);
            return;
        }
        if (Data is not { } data)
            return;
        var b = data.Bounds;
        if (b.Width <= 0 || b.Height <= 0)
            return;
        var m = Matrix.CreateTranslation(-b.X, -b.Y) * Matrix.CreateScale(w / b.Width, h / b.Height);
        using (ctx.PushTransform(m))
            ctx.DrawGeometry(Fill, null, data);
    }
}
