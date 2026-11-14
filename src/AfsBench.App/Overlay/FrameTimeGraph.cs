using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>
/// Linha do frametime (modelo 1): os últimos quadros da esquerda para a direita, picos para cima, e o valor
/// atual numa pílula no meio, como no mockup. Escala fixa em volta da mediana para a linha não "respirar".
/// </summary>
public sealed class FrameTimeGraph : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty = AvaloniaProperty.Register<FrameTimeGraph, IReadOnlyList<double>?>(nameof(Values));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<FrameTimeGraph, IBrush?>(nameof(Stroke));

    private static readonly IBrush PillFill = new SolidColorBrush(Color.Parse("#66000000"));
    private static readonly Typeface Font = new("Bahnschrift Condensed, Bahnschrift, Segoe UI");

    static FrameTimeGraph() => AffectsRender<FrameTimeGraph>(ValuesProperty, StrokeProperty);

    public IReadOnlyList<double>? Values { get => GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    public override void Render(DrawingContext ctx)
    {
        var w = Bounds.Width;
        var h = Bounds.Height;
        var values = Values;
        var pen = new Pen(Stroke ?? Brushes.White, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        var mid = h * 0.6;
        if (values is null || values.Count < 2)
        {
            ctx.DrawLine(pen, new Point(0, mid), new Point(w, mid));
            return;
        }
        var median = values.Order().ElementAt(values.Count / 2);
        var range = Math.Max(4, median * 1.5); // um pico de 2,5x a mediana bate no topo
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            for (var i = 0; i < values.Count; i++)
            {
                var x = w * i / (values.Count - 1);
                var y = Math.Clamp(mid - (values[i] - median) / range * mid, 2, h - 2);
                if (i == 0)
                    g.BeginFigure(new Point(x, y), false);
                else
                    g.LineTo(new Point(x, y));
            }
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, pen, geo);

        var text = new FormattedText(values[^1].ToString("0.0", CultureInfo.GetCultureInfo("pt-BR")) + " MS",
            CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 18, Brushes.White);
        var pill = new Rect(w / 2 - text.Width / 2 - 14, mid - 15, text.Width + 28, 30);
        ctx.DrawRectangle(PillFill, pen, pill, 15, 15);
        ctx.DrawText(text, new Point(pill.X + 14, pill.Y + (30 - text.Height) / 2));
    }
}
