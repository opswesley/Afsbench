using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Media;

namespace AfsBench.App.Controls.Art;

/// <summary>
/// Processador visto de cima: base escura fina com os contatos dourados e a tampa toda em alumínio (sem placa verde).
/// A marca sai na cor da peça, o modelo em grafite e, se tiver, uma linha de detalhe (clock e soquete).
/// </summary>
public class CpuArt : ArtBase
{
    public static readonly StyledProperty<CpuArtSpec?> SpecProperty =
        AvaloniaProperty.Register<CpuArt, CpuArtSpec?>(nameof(Spec));
    public static readonly StyledProperty<string?> DetailProperty =
        AvaloniaProperty.Register<CpuArt, string?>(nameof(Detail));

    static CpuArt()
    {
        AffectsRender<CpuArt>(SpecProperty, DetailProperty);
    }

    public CpuArtSpec? Spec { get => GetValue(SpecProperty); set => SetValue(SpecProperty, value); }

    /// <summary>Linha pequena embaixo do modelo, por exemplo "3.20 GHz, LGA 2011-3". Opcional.</summary>
    public string? Detail { get => GetValue(DetailProperty); set => SetValue(DetailProperty, value); }

    private static readonly IBrush Aluminio = Degrade(0, 0, 1, 1, (0, "#e3e7ee"), (.45, "#b3bac6"), (1, "#8a92a0"));
    private static readonly IBrush Brilho = Degrade(0, 0, 0, 1, (0, "#ffffff8c"), (.4, "#ffffff00"));
    private static readonly IBrush Dourado = Cor("#c89b3c", .7);

    protected override void Desenhar(DrawingContext dc)
    {
        var spec = Spec ?? new CpuArtSpec("CPU", "", CpuStyle.Generico);

        // Base escura fina com os contatos em cima e embaixo.
        Retangulo(dc, Cor("#0d1218"), Linha("#2f3848"), 70, 12, 160, 160, 12);
        for (int i = 0; i < 10; i++)
        {
            Retangulo(dc, Dourado, null, 82 + i * 14.4, 18, 6, 4, 1);
            Retangulo(dc, Dourado, null, 82 + i * 14.4, 162, 6, 4, 1);
        }
        if (spec.Style == CpuStyle.Ryzen)
        {
            // Triângulo dourado do pino 1, no canto, como nos Ryzen.
            var tri = new StreamGeometry();
            using (var g = tri.Open())
            {
                g.BeginFigure(new Point(74, 168), true);
                g.LineTo(new Point(86, 168));
                g.LineTo(new Point(74, 156));
                g.EndFigure(true);
            }
            dc.DrawGeometry(Cor("#c89b3c"), null, tri);
        }

        // Alavanca do soquete.
        dc.DrawLine(new Pen(Cor("#59627a"), 4, lineCap: PenLineCap.Round), new Point(76, 182), new Point(224, 182));
        dc.DrawEllipse(Cor("#59627a"), null, new Point(76, 182), 5, 5);

        // Tampa de alumínio com sombra.
        Sombra(dc, 84, 26, 132, 132, 8);
        Retangulo(dc, Cor("#20252d"), null, 84, 26, 132, 132, 8);
        var tampa = Tampa(spec.Style);
        dc.DrawGeometry(Aluminio, null, tampa);
        dc.DrawGeometry(Brilho, null, tampa);
        var risco = new Pen(Cor("#7d8594", .5), 1);
        dc.DrawLine(risco, new Point(87, 52), new Point(213, 52));
        dc.DrawLine(risco, new Point(87, 132), new Point(213, 132));
        Retangulo(dc, null, Linha("#ffffff70"), 99, 41, 102, 102, 5);

        Texto(dc, spec.Brand, 150, 84, CorDestaque, 19, FontWeight.ExtraBold, 1.5, 96);
        Texto(dc, spec.Model, 150, 104, Cor("#2a303b"), 12.5, FontWeight.Bold, 0, 96);
        Texto(dc, Detail, 150, 121, Cor("#4b5262"), 9, FontWeight.Normal, 0, 96);
    }

    // O formato da tampa muda um pouco com o tipo: Core tem os recortes dos lados, Ryzen tem os cantos chanfrados.
    private static Geometry Tampa(CpuStyle estilo)
    {
        var rect = new Rect(87, 29, 126, 126);
        switch (estilo)
        {
            case CpuStyle.IntelCore:
            {
                Geometry g = new RectangleGeometry(rect, 7, 7);
                foreach (var x in new[] { 84.0, 207.0 })
                foreach (var y in new[] { 58.0, 114.0 })
                    g = new CombinedGeometry(GeometryCombineMode.Exclude, g, new RectangleGeometry(new Rect(x, y, 9, 12), 2, 2));
                return g;
            }
            case CpuStyle.Ryzen:
            {
                const double c = 10;
                var g = new StreamGeometry();
                using var ctx = g.Open();
                ctx.BeginFigure(new Point(rect.Left + c, rect.Top), true);
                ctx.LineTo(new Point(rect.Right - c, rect.Top));
                ctx.LineTo(new Point(rect.Right, rect.Top + c));
                ctx.LineTo(new Point(rect.Right, rect.Bottom - c));
                ctx.LineTo(new Point(rect.Right - c, rect.Bottom));
                ctx.LineTo(new Point(rect.Left + c, rect.Bottom));
                ctx.LineTo(new Point(rect.Left, rect.Bottom - c));
                ctx.LineTo(new Point(rect.Left, rect.Top + c));
                ctx.EndFigure(true);
                return g;
            }
            default:
                return new RectangleGeometry(rect, 7, 7);
        }
    }
}
