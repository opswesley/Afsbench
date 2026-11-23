using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Controls.Art;

/// <summary>
/// Placa-mãe vista de cima, como o desenho do Início (docs/design-salvo/inicio/modelo-A.html, área de 440x346):
/// soquete com a marca e o modelo, slots DIMM acesos ou vazios, placa de vídeo no x16 com a largura real, placas x1 e
/// x4 extras, M.2, SATA, painel traseiro com USB 3 azul e 2 branca acesas em ordem, LED do RJ45, chipset, BIOS,
/// áudio, e os conectores de 24 pinos e EPS 8 pinos com os cabos. Fica escura também no tema claro.
/// </summary>
public class MotherboardArt : ArtBase
{
    public static readonly StyledProperty<BoardArtSpec?> SpecProperty =
        AvaloniaProperty.Register<MotherboardArt, BoardArtSpec?>(nameof(Spec));

    static MotherboardArt()
    {
        AffectsRender<MotherboardArt>(SpecProperty);
    }

    public BoardArtSpec? Spec { get => GetValue(SpecProperty); set => SetValue(SpecProperty, value); }

    private const double Wd = 420, H = 330;
    protected override double LarguraBase => Wd + 20;
    protected override double AlturaBase => H + 16;

    // Portas do painel traseiro desenhadas (as em uso acendem em ordem).
    public const int PortasUsb3 = 4, PortasUsb2 = 6, PortasSata = 4;

    private static readonly IBrush Pcb = Degrade(0, 0, 1, 1, (0, "#1b212b"), (1, "#141921"));
    private static readonly IBrush Metal = Degrade(0, 0, 0, 1, (0, "#3a4252"), (1, "#262d39"));
    private static readonly IBrush Ihs = Degrade(0, 0, 1, 1, (0, "#c9ced8"), (.55, "#9aa1ae"), (1, "#7d8492"));
    private static readonly IBrush CaboH = Degrade(0, 0, 0, 1, (0, "#2c313a"), (.5, "#3a404b"), (1, "#22262d"));
    private static readonly IBrush CaboV = Degrade(0, 0, 1, 0, (0, "#2c313a"), (.5, "#3a404b"), (1, "#22262d"));
    private static readonly IPen Tracejado = new ImmutablePen(new ImmutableSolidColorBrush(C("#3a4252")), 1, new ImmutableDashStyle([3, 3], 0));
    private static readonly Geometry[] Trilhas = [.. new[]
    {
        "M150,160 v20 h-40 v40", "M158,160 v28 h-36 v40", "M262,120 h12 v-40", "M262,128 h18 v120 h40", "M200,160 v36", "M330,290 h40 v-40",
    }.Select(Geometry.Parse)];
    private static readonly BoxShadows SombraPequena = new(new BoxShadow
    {
        OffsetX = 0, OffsetY = 1.5, Blur = 3, Color = Color.FromArgb(140, 0, 0, 0),
    });

    private static void Sombreado(DrawingContext dc, IBrush? fundo, IPen? borda, double x, double y, double w, double h, double r)
    {
        var rr = new RoundedRect(new Rect(x, y, w, h), r);
        dc.DrawRectangle(Brushes.Transparent, null, rr, SombraPequena);
        dc.DrawRectangle(fundo, borda, rr);
    }

    // As aletas do dissipador (o pattern "fins" do SVG): fundo e listras de 2 a cada 5.
    private static void Aletas(DrawingContext dc, double x, double y, double w, double h, double r, bool deitadas, IPen? borda = null)
    {
        var rr = new RoundedRect(new Rect(x, y, w, h), r);
        dc.DrawRectangle(Brushes.Transparent, null, rr, SombraPequena);
        using (dc.PushClip(rr))
        {
            dc.DrawRectangle(Cor("#2a313d"), null, new Rect(x, y, w, h));
            var listra = Cor("#343c4a");
            if (deitadas)
                for (double yy = Math.Floor(y / 5) * 5; yy < y + h; yy += 5) dc.DrawRectangle(listra, null, new Rect(x, yy, w, 2));
            else
                for (double xx = Math.Floor(x / 5) * 5; xx < x + w; xx += 5) dc.DrawRectangle(listra, null, new Rect(xx, y, 2, h));
        }
        if (borda is not null) dc.DrawRectangle(null, borda, rr);
    }

    protected override void Desenhar(DrawingContext dc)
    {
        var d = Spec ?? new BoardArtSpec();
        using (dc.PushTransform(Matrix.CreateTranslation(0, 16)))
            Placa(dc, d);
        Cabos(dc);
    }

    private void Placa(DrawingContext dc, BoardArtSpec d)
    {
        Retangulo(dc, Pcb, Linha("#2b3240"), 1, 1, Wd - 2, H - 2, 8);

        // Trilhas finas e furos dos parafusos.
        var trilha = Linha("#202836", 1.2);
        foreach (var g in Trilhas) dc.DrawGeometry(null, trilha, g);
        foreach (var (x, y) in new[] { (16.0, 16.0), (Wd - 16, 16.0), (16.0, H - 16), (Wd - 16, H - 16), (205.0, 16.0), (205.0, H - 16), (Wd - 60, 170.0) })
            dc.DrawEllipse(Cor("#0f1318"), Linha("#3a4252"), new Point(x, y), 5, 5);

        PainelTraseiro(dc, d);

        // Dissipadores do VRM, em volta do soquete.
        Aletas(dc, 62, 22, 146, 20, 4, deitadas: false);
        Aletas(dc, 62, 48, 22, 104, 4, deitadas: true);

        // Soquete, alavanca e a tampa do processador com a marca e o modelo.
        Retangulo(dc, Cor("#0d1116"), Linha("#3a4252"), 96, 50, 108, 104, 5);
        dc.DrawLine(Linha("#6b7485", 2.5, PenLineCap.Round), new Point(98, 158), new Point(202, 158));
        dc.DrawEllipse(Cor("#6b7485"), null, new Point(98, 158), 3, 3);
        Sombreado(dc, Ihs, null, 108, 60, 84, 84, 5);
        Retangulo(dc, null, Linha("#ffffff55"), 112, 64, 76, 76, 4);
        Texto(dc, d.Cpu.Brand, 150, 92, Cor(d.CpuColor), 12.5, FontWeight.ExtraBold, 1, 72);
        Texto(dc, d.Cpu.Model, 150, 108, Cor("#1b212b"), 10, FontWeight.Bold, 0, 72);
        Texto(dc, d.Socket, 150, 122, Cor("#3d4452"), 7.5, FontWeight.Normal, 0, 72);

        Memoria(dc, d);

        // Conector de 24 pinos (a base; o plugue com o cabo vem depois).
        Retangulo(dc, Cor("#0f1318"), Linha("#3a4252"), Wd - 34, 40, 16, 70, 2);

        Pcie(dc, d);

        // M.2: ocupado (dissipador com borda roxa) ou livre (tracejado).
        if (d.M2Used > 0)
        {
            Aletas(dc, 62, 266, 150, 20, 3, deitadas: false, borda: Linha("#7c5cff"));
            dc.DrawEllipse(Cor("#596273"), null, new Point(206, 276), 2.5, 2.5);
            Texto(dc, d.M2Used > 1 ? $"M.2 em uso ({d.M2Used})" : "M.2 em uso", 220, 279, Cor("#b9a8ff"), 7.5, Ancora.Inicio, FontWeight.SemiBold);
        }
        else
        {
            dc.DrawRectangle(null, Tracejado, new RoundedRect(new Rect(62, 268, 150, 16), 3));
            dc.DrawEllipse(Cor("#596273"), null, new Point(206, 276), 2.5, 2.5);
            Texto(dc, "M.2 livre", 220, 279, Cor("#4f5664"), 7.5, Ancora.Inicio);
        }

        // Chipset com dissipador.
        Aletas(dc, Wd - 104, 236, 70, 56, 6, deitadas: false);
        Retangulo(dc, Cor("#1b212b"), null, Wd - 96, 248, 54, 32, 4);
        Texto(dc, d.Chipset, Wd - 69, 264, Cor("#eceff5"), 11, FontWeight.ExtraBold, 0, 50);
        Texto(dc, "chipset", Wd - 69, d.Chipset is null ? 267 : 275, Cor("#7f8899"), 6.5);

        // SATA: as primeiras acesas.
        for (int i = 0; i < PortasSata; i++)
        {
            bool on = i < d.SataUsed;
            Retangulo(dc, Cor(on ? "#5cc8e0" : "#0f1318"), Linha(on ? "#a6e6f2" : "#3a4252"), Wd - 28, 186 + i * 11, 16, 8, 1.5);
        }
        Texto(dc, "SATA", Wd - 20, 182, Cor("#7f8899"), 6);

        // Cabeçotes das ventoinhas, capacitores, áudio, BIOS e a bateria do CMOS.
        for (int i = 0; i < 9; i++) dc.DrawEllipse(Cor("#2d3442"), Linha("#4a5263"), new Point(100 + i * 11, 168), 3.4, 3.4);
        for (int i = 0; i < 4; i++) dc.DrawEllipse(Cor("#2d3442"), Linha("#4a5263"), new Point(90, 66 + i * 22), 3.4, 3.4);
        Retangulo(dc, Cor("#0f1318"), Linha("#3a4252"), 62, 158, 16, 6, 1);
        Texto(dc, "CPU_FAN", 70, 173, Cor("#5d6677"), 5.5);
        Retangulo(dc, Cor("#0f1318"), Linha("#3a4252"), Wd - 60, 18, 16, 6, 1);
        Texto(dc, "SYS_FAN", Wd - 52, 32, Cor("#5d6677"), 5.5);
        Retangulo(dc, Cor("#11151b"), Linha("#3a4252"), 20, 268, 22, 22, 2);
        Texto(dc, "ÁUDIO", 31, 300, Cor("#5d6677"), 5.5);
        Retangulo(dc, Cor("#11151b"), Linha("#3a4252"), 338, 208, 14, 14, 1.5);
        Texto(dc, "BIOS", 345, 230, Cor("#5d6677"), 5.5);
        // Bateria do CMOS: com mais de 4 slots ela sai de baixo dos pentes.
        using (dc.PushOpacity(.7))
            dc.DrawEllipse(Ihs, null, d.Slots.Count > 4 ? new Point(352, 150) : new Point(318, 188), 9, 9);

        // Base do EPS de 8 pinos, em cima à esquerda.
        Retangulo(dc, Cor("#0f1318"), Linha("#3a4252"), 90, 5, 26, 13, 2);
    }

    private void PainelTraseiro(DrawingContext dc, BoardArtSpec d)
    {
        Sombreado(dc, Metal, null, 6, 28, 46, 196, 4);
        Texto(dc, "PAINEL", 29, 40, Cor("#7f8899"), 6.5);
        double y = 48;
        int u3 = Math.Clamp(d.Usb3InUse ?? 0, 0, PortasUsb3), u2 = Math.Clamp(d.Usb2InUse ?? 0, 0, PortasUsb2);
        for (int i = 0; i < PortasUsb3; i++)
        {
            bool on = i < u3;
            Retangulo(dc, Cor(on ? "#3d8bff" : "#1b2230"), Linha(on ? "#8fbaff" : "#3a4252"), 14 + i % 2 * 16, y + i / 2 * 12, 13, 8, 1.5);
        }
        y += 28;
        for (int i = 0; i < PortasUsb2; i++)
        {
            bool on = i < u2;
            Retangulo(dc, Cor(on ? "#cfd5df" : "#1b2230"), Linha(on ? "#eef1f6" : "#3a4252"), 14 + i % 2 * 16, y + i / 2 * 12, 13, 8, 1.5);
        }
        y += 40;
        bool rede = d.Wired == true;
        Retangulo(dc, Cor("#151a22"), Linha(rede ? "#62d79a" : "#3a4252"), 15, y, 26, 22, 2);
        Retangulo(dc, Cor("#0b0e13"), null, 21, y + 6, 14, 11, 1);
        dc.DrawEllipse(Cor(rede ? "#62d79a" : "#2a313d"), null, new Point(18, y + 3), 1.6, 1.6);
        dc.DrawEllipse(Cor(rede ? "#f5a524" : "#2a313d"), null, new Point(38, y + 3), 1.6, 1.6);
        y += 32;
        string[] audio = ["#4fb3ff", "#7ddc6f", "#ff6fa8"];
        for (int i = 0; i < audio.Length; i++) dc.DrawEllipse(Cor(audio[i], .85), null, new Point(20 + i * 8, y + 6), 3.2, 3.2);
    }

    private void Memoria(DrawingContext dc, BoardArtSpec d)
    {
        int n = d.Slots.Count;
        if (n == 0) return;
        const double x0 = 226, sw = 11;
        // Até 4 slots o passo é o do modelo; com mais, aperta para terminar antes do conector de 24 pinos.
        double passo = n == 1 ? 0 : Math.Min(19, (335 - x0 - sw) / (n - 1));
        for (int i = 0; i < n; i++)
        {
            var s = d.Slots[i];
            double x = x0 + i * passo;
            Retangulo(dc, Cor("#0d1116"), Linha("#2f3644"), x, 22, sw, 176, 2);
            Retangulo(dc, Cor("#596273"), null, x - 1, 18, sw + 2, 7, 1.5);
            Retangulo(dc, Cor("#596273"), null, x - 1, 195, sw + 2, 7, 1.5);
            if (s.Used)
            {
                Sombreado(dc, Cor(s.Slow ? "#f5a524" : "#4fd1c5", .88), null, x + 1, 26, sw - 2, 168, 1.5);
                Retangulo(dc, Cor("#0d1116", .35), null, x + 2.5, 34, sw - 5, 150, 1);
            }
            Texto(dc, s.Label, x + sw / 2, 212, Cor(s.Used ? "#a8b0bf" : "#4f5664"), 6.5, FontWeight.Normal, 0, Math.Max(passo, sw) + 2);
        }
    }

    private void Pcie(DrawingContext dc, BoardArtSpec d)
    {
        var x1 = d.Extras.FirstOrDefault(c => c.Width == 1);
        var x4 = d.Extras.FirstOrDefault(c => c != x1);

        void Slot(double y, string label, bool longo)
        {
            double w = longo ? 200 : 60;
            Retangulo(dc, Cor("#0d1116"), Linha("#3a4252"), 62, y, w, 10, 2);
            if (longo) Retangulo(dc, null, Linha("#4a5263", 1.2), 60, y - 2, w + 4, 14, 3);
            if (label.Length > 0) Texto(dc, label, 62 + w + 8, y + 8, Cor("#4f5664"), 7.5, Ancora.Inicio);
        }
        Slot(226, "", true);
        Slot(250, x1 is null ? "PCIE_X1" : "", false);
        Slot(296, x4 is null ? "PCIE_X16_2 (x4)" : "", true);

        // Placa de vídeo dedicada no x16, vista de cima, com a etiqueta da largura de agora.
        if (d.GpuLabel is { } gpu)
        {
            Sombreado(dc, Cor("#8a93a3"), null, 40, 219, 16, 30, 2);
            Sombreado(dc, Cor("#1d222b"), Linha("#3b4352"), 54, 216, 236, 30, 5);
            Retangulo(dc, Cor("#2c333f"), null, 58, 219, 228, 5, 2);
            for (int i = 0; i < 22; i++) Retangulo(dc, Cor("#262c37"), null, 66 + i * 9.6, 227, 5, 15, 1);
            Retangulo(dc, Cor("#1d222b"), null, 150, 226, 118, 16, 3);
            Texto(dc, gpu, 209, 237.5, Cor("#ff9a52"), 8.5, FontWeight.ExtraBold, .8, 112);
            Retangulo(dc, Cor("#ff9a52", .85), null, 286, 222, 6, 18, 1.5);
            if (d.GpuWidth is { } largura)
            {
                // Laranja forte quando roda abaixo da largura máxima dela.
                Retangulo(dc, Cor("#2a1d12"), Linha(d.GpuNarrow ? "#ff9a52" : "#7f8899"), 296, 223, 32, 15, 4);
                Texto(dc, largura, 312, 233.5, Cor(d.GpuNarrow ? "#ffc79c" : "#d5dae4"), 8, FontWeight.Bold);
            }
        }

        if (x1 is not null)
        {
            Sombreado(dc, Cor("#1d222b"), Linha("#5cc8e0"), 64, 246, 62, 17, 3);
            Texto(dc, $"{x1.Label} x1", 95, 257.5, Cor("#a6e6f2"), 7, FontWeight.Bold, 0, 56);
        }
        if (x4 is not null)
        {
            Sombreado(dc, Cor("#1d222b"), Linha("#7c5cff"), 64, 292, 110, 17, 3);
            Texto(dc, x4.Width is { } w ? $"{x4.Label} x{w}" : x4.Label, 119, 303.5, Cor("#c9bcff"), 7, FontWeight.Bold, 0, 104);
        }
    }

    // Os cabos de energia encaixados: EPS 8 pinos saindo por cima e o feixe do ATX 24 pinos saindo pela direita.
    private void Cabos(DrawingContext dc)
    {
        Retangulo(dc, Cor("#181b21"), Linha("#4a5263"), 88, 17, 30, 17, 3);
        for (int i = 0; i < 4; i++)
        {
            Retangulo(dc, Cor("#f5c518"), null, 91 + i * 6.6, 20, 4.6, 4, .8);
            Retangulo(dc, Cor("#2a2d33"), null, 91 + i * 6.6, 27, 4.6, 4, .8);
        }
        dc.DrawRectangle(CaboV, null, new Rect(94, 0, 18, 18));
        var fio = Linha("#16191e", .8);
        for (int i = 0; i < 4; i++) dc.DrawLine(fio, new Point(96 + i * 4.6, 0), new Point(96 + i * 4.6, 17));
        Texto(dc, "CPU 8 pinos", 124, 28, Cor("#7f8899"), 6, Ancora.Inicio);

        const double px = Wd - 36, py = 54;
        Retangulo(dc, Cor("#181b21"), Linha("#4a5263"), px, py, 20, 74, 3);
        string[] cores = ["#f5c518", "#e04848", "#2a2d33", "#f0f0f0"];
        for (int r = 0; r < 12; r++)
        {
            Retangulo(dc, Cor(cores[r % 4], .9), null, px + 3, py + 3 + r * 5.8, 5.5, 4, .8);
            Retangulo(dc, Cor("#2a2d33"), null, px + 11, py + 3 + r * 5.8, 5.5, 4, .8);
        }
        dc.DrawRectangle(CaboH, null, new Rect(px + 20, py + 6, Wd + 20 - (px + 20), 62));
        for (int i = 0; i < 8; i++) dc.DrawLine(fio, new Point(px + 21, py + 10 + i * 7.4), new Point(Wd + 20, py + 10 + i * 7.4));
        // Com mais de 4 slots os pentes chegam perto do conector: o nome vai embaixo do cabo, à direita.
        if ((Spec?.Slots.Count ?? 0) > 4)
            Texto(dc, "ATX 24 pinos", Wd + 18, py + 92, Cor("#7f8899"), 6, Ancora.Fim);
        else
            Texto(dc, "ATX 24 pinos", px - 4, py + 86, Cor("#7f8899"), 6, Ancora.Fim);
    }
}
