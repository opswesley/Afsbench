using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Media;

namespace AfsBench.App.Controls.Art;

/// <summary>
/// Pentes de memória deitados, um por rótulo: placa preta, dissipador grafite com as aletas em cima e um filete
/// fino na cor da peça. SoDimm desenha o pente curto de notebook.
/// </summary>
public class RamArt : ArtBase
{
    public static readonly StyledProperty<RamArtSpec?> SpecProperty =
        AvaloniaProperty.Register<RamArt, RamArtSpec?>(nameof(Spec));

    static RamArt()
    {
        AffectsRender<RamArt>(SpecProperty);
    }

    public RamArtSpec? Spec { get => GetValue(SpecProperty); set => SetValue(SpecProperty, value); }

    private const double AlturaPente = 50;
    private const double Passo = 64; // pente + espaço, como no modelo (y 8, 72 e 136)

    private static readonly IBrush Dissipador = Degrade(0, 0, 0, 1, (0, "#4a505c"), (.55, "#2a2e36"), (1, "#1a1d22"));
    private static readonly IBrush Placa = Cor("#0b0c0f");
    private static readonly IBrush Chip = Cor("#15181d");
    private static readonly IBrush Ouro = Cor("#d4a542");

    protected override void Desenhar(DrawingContext dc)
    {
        var spec = Spec ?? new RamArtSpec([""], false);
        var rotulos = spec.Labels.Count > 0 ? spec.Labels : [""];
        int n = rotulos.Count;

        // Até 3 pentes cabem no tamanho do modelo; com mais, o conjunto todo diminui por igual.
        double altura = Passo * n - (Passo - AlturaPente);
        double escala = Math.Min(1, (AlturaBase - 16) / altura);
        double topo = (AlturaBase - altura * escala) / 2;
        var m = Matrix.CreateTranslation(0, topo / escala) * Matrix.CreateScale(escala, escala)
              * Matrix.CreateTranslation(LarguraBase * (1 - escala) / 2, 0);
        using (dc.PushTransform(m))
        {
            for (int i = 0; i < n; i++)
            {
                if (spec.SoDimm) Pente(dc, 75, i * Passo, 150, rotulos[i], soDimm: true);
                else Pente(dc, 22, i * Passo, 256, rotulos[i], soDimm: false);
            }
        }
    }

    private void Pente(DrawingContext dc, double x, double y, double w, string rotulo, bool soDimm)
    {
        // Placa preta com o chanfro recortado (fica a cor do fundo, seja qual for).
        double chanfro = x + w * (121.0 / 256);
        Sombra(dc, x, y, w, AlturaPente - 8, 3);
        dc.DrawGeometry(Placa, null, new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(x, y, w, AlturaPente), 3, 3),
            new RectangleGeometry(new Rect(chanfro, y + 42, 6, 9))));

        // Chips (aparecem por baixo do dissipador).
        int chips = (int)Math.Floor((w - 20) / 29.5);
        for (int i = 0; i < chips; i++) Retangulo(dc, Chip, null, x + 14 + i * 29.5, y + 18, 22, 14, 1.5);

        // Dissipador com o perfil das aletas em cima.
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(x, y + 34), true);
            c.LineTo(new Point(x, y + 6));
            double px = x, py = y + 6;
            void Rel(double dx, double dy) { px += dx; py += dy; c.LineTo(new Point(px, py)); }
            Rel(10, -6);
            if (soDimm)
            {
                Rel(w - 20, 0);
            }
            else
            {
                // l10 -6 h40 l6 4 h44 l6 -4 h44 l6 4 h44 l6 -4 h40 l10 6 (soma 256)
                Rel(40, 0); Rel(6, 4); Rel(44, 0); Rel(6, -4); Rel(44, 0); Rel(6, 4); Rel(44, 0); Rel(6, -4); Rel(40, 0);
            }
            Rel(10, 6);
            c.LineTo(new Point(x + w, y + 34));
            c.EndFigure(true);
        }
        dc.DrawGeometry(Dissipador, null, g);
        dc.DrawLine(new Pen(Cor("#ffffff22"), 1.5), new Point(x + 8, y + 14), new Point(x + w - 8, y + 14));
        dc.DrawLine(new Pen(new SolidColorBrush(Cor0(CorDestaque), .9).ToImmutable(), 1.6), new Point(x + 4, y + 33), new Point(x + w - 4, y + 33));

        // Etiqueta escura com o nome.
        double ew = Math.Min(116, w - 30), ex = x + w / 2 - ew / 2 - 1;
        Retangulo(dc, Cor("#0b1416", .55), null, ex, y + 16, ew, 13, 2);
        Texto(dc, rotulo, ex + ew / 2, y + 26, Cor("#d5dae4"), 8.5, FontWeight.Bold, .5, ew - 6);

        // Contatos dourados, com o chanfro fora do centro.
        int contatos = (int)Math.Floor((w - 12) / 4.75) + 1;
        for (int i = 0; i < contatos; i++)
        {
            double gx = x + 8 + i * 4.75;
            if (gx > chanfro - 1 && gx < chanfro + 7) continue;
            Retangulo(dc, Ouro, null, gx, y + 40, 2.8, 9);
        }
    }

    // A cor da peça em si, para montar o filete com opacidade.
    private static Color Cor0(IBrush b) => b is ISolidColorBrush s ? s.Color : Colors.White;
}
