using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Media;

namespace AfsBench.App.Controls.Art;

/// <summary>
/// Notebook aberto, como o desenho do Início (docs/design-salvo/inicio/modelo-A.html, área de 420x320): a tela mostra
/// a resolução e os Hz, com a barra de tarefas e a bateria; no apoio de mãos vai o adesivo do processador (intel ou
/// AMD) e o da NVIDIA só quando tem placa dedicada; portas nas laterais e o LED de carga na frente.
/// </summary>
public class LaptopArt : ArtBase
{
    public static readonly StyledProperty<LaptopArtSpec?> SpecProperty =
        AvaloniaProperty.Register<LaptopArt, LaptopArtSpec?>(nameof(Spec));

    static LaptopArt()
    {
        AffectsRender<LaptopArt>(SpecProperty);
    }

    public LaptopArtSpec? Spec { get => GetValue(SpecProperty); set => SetValue(SpecProperty, value); }

    protected override double LarguraBase => 420;
    protected override double AlturaBase => 320;

    private static readonly IBrush Tampa = Degrade(0, 0, 0, 1, (0, "#2a303b"), (1, "#1c2129"));
    private static readonly IBrush Parede = Degrade(0, 0, 1, 1, (0, "#2b2266"), (.55, "#1a2a5c"), (1, "#0f1730"));
    private static readonly IBrush Mancha1 = Radial(.3, .35, .5, "#7c5cff", .75);
    private static readonly IBrush Mancha2 = Radial(.75, .7, .45, "#3aa0ff", .6);
    private static readonly IBrush Base = Degrade(0, 0, 0, 1, (0, "#313845"), (1, "#232933"));
    private static readonly IBrush Labio = Degrade(0, 0, 0, 1, (0, "#1d222b"), (1, "#14181f"));
    private static readonly Geometry Deck = Geometry.Parse("M58,198 H362 L404,300 A6,6 0 0 1 398,307 H22 A6,6 0 0 1 16,300 Z");
    private static readonly Geometry Frente = Geometry.Parse("M16,300 A6,6 0 0 0 22,307 H398 A6,6 0 0 0 404,300 V305 A7,7 0 0 1 397,312 H23 A7,7 0 0 1 16,305 Z");
    private static readonly Geometry Teclado = Geometry.Parse("M84,206 H336 L352,262 H68 Z");
    private static readonly Geometry Touchpad = Geometry.Parse("M168,270 H252 L256,298 H164 Z");
    private static readonly Geometry Wifi = Geometry.Parse("M291,176 q4,-5 8,0 M293,176.5 q2,-2.5 4,0");

    private static IBrush Radial(double cx, double cy, double r, string cor, double opacidade)
    {
        var c = C(cor);
        var b = new RadialGradientBrush
        {
            Center = new RelativePoint(cx, cy, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(cx, cy, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(r, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(r, RelativeUnit.Relative),
        };
        b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(opacidade * 255), c.R, c.G, c.B), 0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
        return b.ToImmutable();
    }

    private static readonly BoxShadows SombraGrande = new(new BoxShadow
    {
        OffsetX = 0, OffsetY = 6, Blur = 12, Color = Color.FromArgb(140, 0, 0, 0),
    });

    protected override void Desenhar(DrawingContext dc)
    {
        var d = Spec ?? new LaptopArtSpec();

        // Tampa e tela.
        var tampa = new RoundedRect(new Rect(64, 8, 292, 186), 11);
        dc.DrawRectangle(Brushes.Transparent, null, tampa, SombraGrande);
        dc.DrawRectangle(Tampa, Linha("#3a4250"), tampa);
        Retangulo(dc, Cor("#07090d"), null, 70, 14, 280, 172, 7);
        var tela = new Rect(76, 20, 268, 160);
        using (dc.PushClip(new RoundedRect(tela, 3)))
        {
            dc.DrawRectangle(Parede, null, tela);
            dc.DrawRectangle(Mancha1, null, tela);
            dc.DrawRectangle(Mancha2, null, tela);
            Texto(dc, d.Resolution ?? "sem leitura", 210, 88, Cor("#ffffff", .95), 17, FontWeight.Bold, 0, 240);
            Texto(dc, d.Hz is { } hz ? $"{hz} Hz" : null, 210, 106, Cor("#d9dcff", .85), 10.5);

            // Barra de tarefas com o Wi-Fi e a bateria.
            dc.DrawRectangle(Cor("#0b0f1acc"), null, new Rect(76, 166, 268, 14));
            for (int i = 0; i < 5; i++) Retangulo(dc, Cor("#ffffff", i == 0 ? .9 : .35), null, 186 + i * 10, 169.5, 7, 7, 1.5);
            dc.DrawGeometry(null, Linha("#ffffffd9", 1), Wifi);
            Retangulo(dc, null, Linha("#ffffffd9", .9), 305, 170, 16, 7, 1.5);
            Retangulo(dc, Cor("#ffffff", .85), null, 321, 172, 1.5, 3);
            if (d.Battery is { } b)
            {
                Retangulo(dc, Cor(b > 20 ? "#62d79a" : "#ff6b70"), null, 306.3, 171.3, 13.4 * b / 100, 4.4, .8);
                Texto(dc, $"{b}%", 326, 176.5, Cor("#ffffff", .85), 5.5, Ancora.Inicio);
            }
        }
        dc.DrawEllipse(Cor("#3a4250"), null, new Point(210, 11.5), 1.6, 1.6);

        // Dobradiça e a base em perspectiva.
        Retangulo(dc, Cor("#15191f"), null, 96, 192, 228, 7, 3);
        // Sombra da base: a mesma forma, mais embaixo e escura (a sombra de caixa ficaria quadrada).
        using (dc.PushTransform(Matrix.CreateTranslation(0, 5)))
            dc.DrawGeometry(Cor("#000000", .35), null, Deck);
        dc.DrawGeometry(Base, Linha("#3a4250"), Deck);
        dc.DrawLine(Linha("#58616f"), new Point(58, 198.6), new Point(362, 198.6));
        dc.DrawGeometry(Labio, null, Frente);
        Retangulo(dc, Cor(d.Charging ? "#f5a524" : "#62d79a"), null, 196, 309, 28, 2.4, 1.2);

        // Teclado: cada fileira um pouco mais larga, por causa da perspectiva.
        dc.DrawGeometry(Cor("#161a21"), null, Teclado);
        const int fileiras = 5;
        var tecla = Cor("#232934");
        var bordaTecla = Linha("#7c5cff22");
        for (int r = 0; r < fileiras; r++)
        {
            double t = r / (double)(fileiras - 1), y = 209 + r * 10.4, x0 = 86 - t * 14, x1 = 334 + t * 14;
            int n = r == fileiras - 1 ? 10 : 14;
            double w = (x1 - x0) / n;
            for (int k = 0; k < n; k++)
            {
                bool espaco = r == fileiras - 1 && k == 4;
                if (r == fileiras - 1 && k == 5) continue;
                Retangulo(dc, tecla, bordaTecla, x0 + k * w + 1, y, (espaco ? 2 * w : w) - 2, 8.4, 1.6);
            }
        }
        dc.DrawGeometry(Cor("#2a303b"), Linha("#3d4553"), Touchpad);

        Adesivos(dc, d);

        // Portas nas laterais, inclinadas como a base.
        int u3 = d.Usb3InUse ?? 0;
        Porta(dc, 38, 266, 9, u3 >= 1, "#3d8bff", -67);
        Porta(dc, 46, 246, 9, false, "#b6a8ff", -67);
        Porta(dc, 372, 236, 10, u3 >= 2, "#3d8bff", 67);
        Porta(dc, 381, 258, 10, u3 >= 3, "#3d8bff", 67);
    }

    private void Adesivos(DrawingContext dc, LaptopArtSpec d)
    {
        bool intel = d.Cpu.Style is CpuStyle.IntelCore or CpuStyle.Aluminio || d.Cpu.Brand == "INTEL";
        double sx = d.DedicatedLabel is null ? 320 : 298, sy = 274;
        Retangulo(dc, Cor(intel ? "#0d2b5c" : "#1a1206"), Linha(d.CpuColor), sx, sy, 34, 24, 3);
        Texto(dc, intel ? "intel" : "AMD", sx + 17, sy + 10, Cor(d.CpuColor), 6.5, FontWeight.ExtraBold);
        Texto(dc, AdesivoCpu(d.Cpu), sx + 17, sy + 19, Cor("#ffffff"), 6.5, FontWeight.Bold, 0, 30);

        if (d.DedicatedLabel is { } g)
        {
            bool amd = d.DedicatedVendor == GpuVendor.Amd;
            const double gx = 340, gy = 274;
            Retangulo(dc, Cor(amd ? "#1a0707" : "#0f1a05"), Linha(amd ? "#ed1c24" : "#76b900"), gx, gy, 38, 24, 3);
            Texto(dc, amd ? "RADEON" : "NVIDIA", gx + 19, gy + 10, Cor(amd ? "#ed1c24" : "#76b900"), 6.5, FontWeight.ExtraBold);
            Texto(dc, g, gx + 19, gy + 19, Cor("#ffffff"), 6.5, FontWeight.Bold, 0, 34);
        }
    }

    /// <summary>A segunda linha do adesivo: "RYZEN", "CORE i5", "XEON" ou a marca.</summary>
    internal static string AdesivoCpu(CpuArtSpec cpu)
    {
        if (cpu.Style == CpuStyle.IntelCore)
        {
            var nivel = cpu.Model.Split(' ', '-').FirstOrDefault(p => p.Length == 2 && p[0] is 'i' or 'I' && char.IsAsciiDigit(p[1]));
            return nivel is null ? "CORE" : $"CORE {nivel.ToLowerInvariant()}";
        }
        return cpu.Brand;
    }

    private static void Porta(DrawingContext dc, double x, double y, double w, bool on, string cor, double graus)
    {
        var m = Matrix.CreateTranslation(-x, -y) * Matrix.CreateRotation(graus * Math.PI / 180) * Matrix.CreateTranslation(x, y);
        using (dc.PushTransform(m))
            Retangulo(dc, Cor(on ? cor : "#0f1318"), Linha(on ? "#ffffffaa" : "#3a4250"), x, y, w, 4.5, 1);
    }
}
