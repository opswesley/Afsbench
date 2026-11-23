using Avalonia;
using Avalonia.Controls;
using System.Collections.Concurrent;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;

namespace AfsBench.App.Controls.Art;

/// <summary>
/// Base dos desenhos das peças. Desenha numa área de 300x200 (a mesma do modelo em SVG; a placa-mãe e o notebook
/// usam a área do SVG deles) e aumenta ou diminui por igual até caber no controle, sempre no meio. A peça fica escura
/// mesmo no tema claro: só a cor (Accent) muda.
/// </summary>
public abstract class ArtBase : Control
{
    /// <summary>Largura da área do desenho (o viewBox do SVG do modelo).</summary>
    protected virtual double LarguraBase => 300;
    protected virtual double AlturaBase => 200;

    public static readonly StyledProperty<IBrush?> AccentProperty =
        AvaloniaProperty.Register<ArtBase, IBrush?>(nameof(Accent));

    static ArtBase()
    {
        AffectsRender<ArtBase>(AccentProperty);
        // Textos na cor antiga não servem mais.
        AccentProperty.Changed.AddClassHandler<ArtBase>((a, _) => a._textos.Clear());
    }

    public IBrush? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    /// <summary>Cor da peça, ou um cinza claro quando ninguém passou cor.</summary>
    protected IBrush CorDestaque => Accent ?? Cor("#C7D0F0");

    protected override Size MeasureOverride(Size availableSize)
    {
        // Sem tamanho definido, usa a área do desenho; com só uma das medidas, mantém a proporção.
        double w = availableSize.Width, h = availableSize.Height;
        if (double.IsInfinity(w) && double.IsInfinity(h)) return new Size(LarguraBase, AlturaBase);
        if (double.IsInfinity(w)) return new Size(h * LarguraBase / AlturaBase, h);
        if (double.IsInfinity(h)) return new Size(w, w * AlturaBase / LarguraBase);
        return new Size(w, h);
    }

    public sealed override void Render(DrawingContext context)
    {
        base.Render(context);
        var tam = Bounds.Size;
        if (tam.Width <= 0 || tam.Height <= 0) return;
        double s = Math.Min(tam.Width / LarguraBase, tam.Height / AlturaBase);
        double ox = (tam.Width - LarguraBase * s) / 2, oy = (tam.Height - AlturaBase * s) / 2;
        using (context.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(ox, oy)))
            Desenhar(context);
    }

    /// <summary>Desenha a peça nas coordenadas da área (300x200, ou a do desenho).</summary>
    protected abstract void Desenhar(DrawingContext dc);

    // ---------- ajudas de desenho ----------

    /// <summary>Cor no formato do SVG: #rrggbb ou #rrggbbaa (o alfa vem no fim, ao contrário do Avalonia).</summary>
    protected static Color C(string hex)
    {
        if (hex.Length == 9) hex = "#" + hex.Substring(7, 2) + hex.Substring(1, 6);
        return Color.Parse(hex);
    }

    // Pincéis e canetas imutáveis e guardados: podem ficar em campos estáticos sem amarrar numa thread, e cada quadro
    // (a ventoinha gira a 60 por segundo) reaproveita os mesmos em vez de criar outros.
    private static readonly ConcurrentDictionary<(string, double), IImmutableBrush> Pinceis = new();
    private static readonly ConcurrentDictionary<(string, double, PenLineCap), IPen> Canetas = new();

    protected static IBrush Cor(string hex, double opacidade = 1) => CorImutavel(hex, opacidade);

    private static IImmutableBrush CorImutavel(string hex, double opacidade) =>
        Pinceis.GetOrAdd((hex, opacidade), k => new ImmutableSolidColorBrush(C(k.Item1), k.Item2));

    protected static IPen Linha(string hex, double espessura = 1, PenLineCap ponta = PenLineCap.Flat) =>
        Canetas.GetOrAdd((hex, espessura, ponta), k => new ImmutablePen(CorImutavel(k.Item1, 1), k.Item2, lineCap: k.Item3));

    /// <summary>Degradê linear com pontos relativos à peça (0 a 1), como o objectBoundingBox do SVG.</summary>
    protected static IBrush Degrade(double x1, double y1, double x2, double y2, params (double pos, string cor)[] paradas)
    {
        var b = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(x1, y1, RelativeUnit.Relative),
            EndPoint = new RelativePoint(x2, y2, RelativeUnit.Relative),
        };
        foreach (var (pos, cor) in paradas) b.GradientStops.Add(new GradientStop(C(cor), pos));
        return b.ToImmutable();
    }

    protected static void Retangulo(DrawingContext dc, IBrush? fundo, IPen? borda, double x, double y, double w, double h, double r = 0)
    {
        // A borda do SVG fica metade para dentro e metade para fora, igual ao Avalonia.
        dc.DrawRectangle(fundo, borda, new RoundedRect(new Rect(x, y, w, h), r));
    }

    /// <summary>Sombra embaixo, como o feDropShadow do modelo (dy 6, desfoque 6, preto a 55%).</summary>
    protected static void Sombra(DrawingContext dc, double x, double y, double w, double h, double r = 0)
    {
        var sombra = new BoxShadows(new BoxShadow
        {
            OffsetX = 0, OffsetY = 6, Blur = 12, Color = Color.FromArgb(140, 0, 0, 0),
        });
        dc.DrawRectangle(Brushes.Transparent, null, new RoundedRect(new Rect(x, y, w, h), r), sombra);
    }

    /// <summary>
    /// Texto centrado em x com a linha de base em y (como o text-anchor="middle" do SVG). Se passar de larguraMax,
    /// a letra diminui até caber.
    /// </summary>
    protected void Texto(DrawingContext dc, string? texto, double x, double y, IBrush cor, double tamanho,
        FontWeight peso = FontWeight.Normal, double espaco = 0, double larguraMax = double.PositiveInfinity) =>
        Texto(dc, texto, x, y, cor, tamanho, Ancora.Meio, peso, espaco, larguraMax);

    /// <summary>Onde o x do texto fica: no começo, no meio ou no fim (o text-anchor do SVG).</summary>
    protected enum Ancora { Inicio, Meio, Fim }

    /// <summary>Texto com a linha de base em y e o x no começo, no meio ou no fim. Diminui até caber em larguraMax.</summary>
    protected void Texto(DrawingContext dc, string? texto, double x, double y, IBrush cor, double tamanho, Ancora ancora,
        FontWeight peso = FontWeight.Normal, double espaco = 0, double larguraMax = double.PositiveInfinity)
    {
        if (string.IsNullOrWhiteSpace(texto)) return;
        var fonte = this.TryFindResource("Afs.Font", out var f) && f is FontFamily ff ? ff : FontFamily.Default;
        // O texto só é montado de novo quando algo dele muda (texto, cor, fonte, tamanho); a posição não entra.
        var chave = new ChaveTexto(texto, cor, fonte, tamanho, peso, espaco, larguraMax);
        if (!_textos.TryGetValue(chave, out var layout))
        {
            var tipo = new Typeface(fonte, FontStyle.Normal, peso);
            layout = new TextLayout(texto, tipo, tamanho, cor, letterSpacing: espaco);
            if (layout.Width > larguraMax && layout.Width > 0)
            {
                double novo = Math.Max(4, tamanho * larguraMax / layout.Width);
                layout = new TextLayout(texto, tipo, novo, cor, letterSpacing: espaco * novo / tamanho);
            }
            if (_textos.Count >= 96) _textos.Clear(); // não deixa crescer sem fim se os nomes trocarem muito
            _textos[chave] = layout;
        }
        double dx = ancora switch { Ancora.Inicio => 0, Ancora.Fim => layout.Width, _ => layout.Width / 2 };
        layout.Draw(dc, new Point(x - dx, y - layout.Baseline));
    }

    private readonly record struct ChaveTexto(string Texto, IBrush Cor, FontFamily Fonte, double Tamanho,
        FontWeight Peso, double Espaco, double LarguraMax);

    private readonly Dictionary<ChaveTexto, TextLayout> _textos = new();

    /// <summary>Quantos textos estão guardados. Existe para os testes.</summary>
    internal int TextosGuardados => _textos.Count;
}
