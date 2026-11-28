using System.Diagnostics;
using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Controls.Art;

/// <summary>
/// Placa de vídeo vista de frente: suporte com DisplayPort e HDMI, corpo grafite, 2 ou 3 ventoinhas de 9 pás
/// curvas lisas, conector de energia em cima e contatos PCIe embaixo. As ventoinhas giram enquanto Spinning
/// estiver ligado e o controle estiver na tela. Integrada desenha só o chip.
/// </summary>
public class GpuArt : ArtBase
{
    public static readonly StyledProperty<GpuArtSpec?> SpecProperty =
        AvaloniaProperty.Register<GpuArt, GpuArtSpec?>(nameof(Spec));
    public static readonly StyledProperty<bool> SpinningProperty =
        AvaloniaProperty.Register<GpuArt, bool>(nameof(Spinning));

    /// <summary>Uma volta a cada 1,6 segundo, como no modelo.</summary>
    private const double GrausPorSegundo = 360 / 1.6;

    static GpuArt()
    {
        AffectsRender<GpuArt>(SpecProperty);
        SpinningProperty.Changed.AddClassHandler<GpuArt>((g, _) => g.AtualizarGiro());
    }

    public GpuArtSpec? Spec { get => GetValue(SpecProperty); set => SetValue(SpecProperty, value); }
    public bool Spinning { get => GetValue(SpinningProperty); set => SetValue(SpinningProperty, value); }

    private DispatcherTimer? _timer;
    private readonly Stopwatch _relogio = new();
    private double _anguloParado; // onde a ventoinha parou, para voltar a girar dali

    /// <summary>Se o timer do giro está ligado agora. Existe para os testes.</summary>
    internal bool Girando => _timer?.IsEnabled == true;

    private double Angulo => (_anguloParado + _relogio.Elapsed.TotalSeconds * GrausPorSegundo) % 360;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        AfsBench.App.Theme.LightMode.Changed += OnLightChanged;
        AtualizarGiro();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        AfsBench.App.Theme.LightMode.Changed -= OnLightChanged;
        AtualizarGiro(saindo: true);
    }

    private void OnLightChanged(bool _) => AtualizarGiro();

    // Liga o timer só quando precisa girar e está na tela; desliga em qualquer outro caso.
    private void AtualizarGiro(bool saindo = false)
    {
        // Modo leve: a ventoinha fica parada (sem timer, sem redesenho).
        bool deveGirar = Spinning && !AfsBench.App.Theme.LightMode.IsOn && !saindo && this.IsAttachedToVisualTree();
        if (deveGirar && !Girando)
        {
            _timer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => InvalidateVisual());
            _relogio.Restart();
            _timer.Start();
        }
        else if (!deveGirar && Girando)
        {
            _anguloParado = Angulo;
            _relogio.Reset();
            _timer!.Stop();
            InvalidateVisual();
        }
    }

    private static readonly IBrush Corpo = Degrade(0, 0, 0, 1, (0, "#3a4250"), (.5, "#252b35"), (1, "#1a1e25"));
    private static readonly IBrush Metal = Degrade(0, 0, 1, 0, (0, "#b8bfcb"), (1, "#7d8594"));
    private static readonly IBrush Pa = Degrade(0, 0, 1, 1, (0, "#46505f"), (1, "#262c36"));
    private static readonly IBrush Ouro = Cor("#d4a542");
    private static readonly IBrush Porta = Cor("#20252e");
    private static readonly IPen Borda = Linha("#4a5363");

    protected override void Desenhar(DrawingContext dc)
    {
        var spec = Spec ?? new GpuArtSpec("", GpuVendor.Generico, 2, false);
        if (spec.Integrated) { Integrada(dc, spec); return; }

        // Suporte com as saídas: 3 DisplayPort e 1 HDMI.
        Retangulo(dc, Metal, null, 6, 34, 16, 132, 2);
        Retangulo(dc, Porta, null, 9, 52, 10, 16, 2);
        Retangulo(dc, Porta, null, 9, 74, 10, 16, 2);
        Retangulo(dc, Porta, null, 9, 96, 10, 16, 2);
        Retangulo(dc, Porta, null, 9, 118, 10, 13, 3);

        // Corpo e cooler, com dois reflexos claros nos cantos.
        Sombra(dc, 20, 30, 272, 132, 14);
        Retangulo(dc, Corpo, Borda, 20, 30, 272, 132, 14);
        dc.DrawGeometry(Cor("#ffffff10"), null, ReflexoCima);
        dc.DrawGeometry(Cor("#ffffff0d"), null, ReflexoBaixo);

        double angulo = Girando ? Angulo : _anguloParado;
        if (spec.Fans >= 3)
        {
            foreach (var cx in new[] { 80.0, 156, 232 }) Ventoinha(dc, cx, 96, 32, angulo);
        }
        else
        {
            Ventoinha(dc, 96, 96, 50, angulo);
            Ventoinha(dc, 216, 96, 50, angulo);
        }

        // Conector de energia em cima.
        Retangulo(dc, Cor("#15181d"), Borda, 236, 20, 34, 12, 2);
        for (int i = 0; i < 4; i++) Retangulo(dc, Cor("#2b3038"), null, 240 + i * 7.5, 23, 4.5, 6, 1);

        // Contatos PCIe embaixo.
        Retangulo(dc, Ouro, null, 44, 162, 20, 10);
        for (int i = 0; i < 22; i++) Retangulo(dc, Ouro, null, 70 + i * 5.2, 162, 3.4, 10);

        // Nome em cima, dentro do corpo escuro (entre o topo e as ventoinhas), para ler em qualquer tema.
        Texto(dc, spec.Label, 156, 41, Cor("#e9eeff"), 8.5, FontWeight.ExtraBold, 1.1, 120);
    }

    private static readonly Geometry ReflexoCima = Poligono((20, 66), (46, 30), (96, 30), (76, 66));
    private static readonly Geometry ReflexoBaixo = Poligono((292, 120), (266, 162), (220, 162), (246, 120));

    private static Geometry Poligono(params (double x, double y)[] pts)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(pts[0].x, pts[0].y), true);
            for (int i = 1; i < pts.Length; i++) c.LineTo(new Point(pts[i].x, pts[i].y));
            c.EndFigure(true);
        }
        return g;
    }

    // As pás de cada tamanho de ventoinha são montadas uma vez só e depois só giram.
    private static readonly Dictionary<double, Geometry[]> PasPorRaio = new();

    private void Ventoinha(DrawingContext dc, double cx, double cy, double r, double angulo)
    {
        dc.DrawEllipse(Cor("#0b0e13"), Linha("#454e5f", 1.5), new Point(cx, cy), r + 5, r + 5);

        var giro = Matrix.CreateRotation(angulo * Math.PI / 180) * Matrix.CreateTranslation(cx, cy);
        using (dc.PushTransform(giro))
        {
            foreach (var pa in Pas(r)) dc.DrawGeometry(Pa, null, pa);
            double r0 = r * .32;
            dc.DrawEllipse(Cor("#171b22"), Linha("#4a5363"), default, r0 + 2, r0 + 2);
            dc.DrawEllipse(CorDestaque, null, default, r * .17, r * .17);
        }
    }

    // 9 pás curvas lisas com espaço entre elas, centradas em (0, 0): do cubo até a borda, inclinadas.
    private static Geometry[] Pas(double r)
    {
        lock (PasPorRaio)
        {
            if (PasPorRaio.TryGetValue(r, out var pronto)) return pronto;
            double r0 = r * .32, r1 = r * .93, rm = r * .62;
            static Point P(double rr, double a) => new(rr * Math.Cos(a * Math.PI / 180), rr * Math.Sin(a * Math.PI / 180));
            var pas = new Geometry[9];
            for (int i = 0; i < 9; i++)
            {
                double a = i * 40;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(P(r0, a), true);
                    c.QuadraticBezierTo(P(rm, a + 14), P(r1, a + 34));
                    c.ArcTo(P(r1, a + 58), new Size(r1, r1), 0, false, SweepDirection.Clockwise);
                    c.QuadraticBezierTo(P(rm, a + 34), P(r0, a + 24));
                    c.EndFigure(true);
                }
                pas[i] = g;
            }
            PasPorRaio[r] = pas;
            return pas;
        }
    }

    // Vídeo integrado: só o chip, sem ventoinha, com um anel na cor da peça em volta do núcleo.
    private void Integrada(DrawingContext dc, GpuArtSpec spec)
    {
        Sombra(dc, 80, 22, 140, 140, 10);
        Retangulo(dc, Cor("#0d1218"), Linha("#2f3848"), 80, 22, 140, 140, 10);
        for (int i = 0; i < 9; i++)
        {
            Retangulo(dc, Cor("#c89b3c", .7), null, 92 + i * 13.5, 28, 6, 4, 1);
            Retangulo(dc, Cor("#c89b3c", .7), null, 92 + i * 13.5, 152, 6, 4, 1);
        }
        Retangulo(dc, Corpo, Linha("#4a5363"), 108, 44, 84, 76, 5);
        Retangulo(dc, null, new Pen(CorDestaque, 1.6), 114, 50, 72, 64, 4);
        Retangulo(dc, Cor("#ffffff10"), null, 114, 50, 72, 22, 4);
        Texto(dc, "GPU", 150, 88, CorDestaque, 14, FontWeight.ExtraBold, 1.2, 64);
        Texto(dc, spec.Label, 150, 140, Cor("#c7d0f0"), 8.5, FontWeight.Bold, .5, 128);
    }
}
