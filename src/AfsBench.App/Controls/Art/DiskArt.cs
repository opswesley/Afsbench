using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Media;

namespace AfsBench.App.Controls.Art;

/// <summary>
/// Discos: o HD aberto (prato e agulha) atrás, o SSD SATA na frente com os conectores na borda curta de cima e,
/// se tiver, um NVMe (pente M.2) na frente de tudo. Cada combinação acha seu lugar no quadro.
/// </summary>
public class DiskArt : ArtBase
{
    public static readonly StyledProperty<DiskArtSpec?> SpecProperty =
        AvaloniaProperty.Register<DiskArt, DiskArtSpec?>(nameof(Spec));

    // Textos opcionais, como no modelo ("GIGABYTE", "SSD 480 GB, SATA", "C: sistema", "Z: Seagate 2 TB").
    public static readonly StyledProperty<string?> SsdBrandProperty =
        AvaloniaProperty.Register<DiskArt, string?>(nameof(SsdBrand));
    public static readonly StyledProperty<string?> SsdDetailProperty =
        AvaloniaProperty.Register<DiskArt, string?>(nameof(SsdDetail));
    public static readonly StyledProperty<string?> SsdCaptionProperty =
        AvaloniaProperty.Register<DiskArt, string?>(nameof(SsdCaption));
    public static readonly StyledProperty<string?> HddCaptionProperty =
        AvaloniaProperty.Register<DiskArt, string?>(nameof(HddCaption));

    static DiskArt()
    {
        AffectsRender<DiskArt>(SpecProperty, SsdBrandProperty, SsdDetailProperty, SsdCaptionProperty, HddCaptionProperty);
    }

    public DiskArtSpec? Spec { get => GetValue(SpecProperty); set => SetValue(SpecProperty, value); }
    /// <summary>Marca grande na etiqueta do SSD. Sem valor, fica "SSD".</summary>
    public string? SsdBrand { get => GetValue(SsdBrandProperty); set => SetValue(SsdBrandProperty, value); }
    /// <summary>Linha pequena da etiqueta do SSD. Sem valor, fica "SATA".</summary>
    public string? SsdDetail { get => GetValue(SsdDetailProperty); set => SetValue(SsdDetailProperty, value); }
    /// <summary>Texto embaixo no SSD, por exemplo "C: sistema". Opcional.</summary>
    public string? SsdCaption { get => GetValue(SsdCaptionProperty); set => SetValue(SsdCaptionProperty, value); }
    /// <summary>Texto embaixo no HD, por exemplo "Z: Seagate 2 TB". Opcional.</summary>
    public string? HddCaption { get => GetValue(HddCaptionProperty); set => SetValue(HddCaptionProperty, value); }

    private static readonly IBrush CaixaHd = Degrade(0, 0, 1, 1, (0, "#d3d8e0"), (1, "#8a92a0"));
    private static readonly IBrush CaixaSsd = Degrade(0, 0, 1, 1, (0, "#2c333f"), (1, "#191d24"));
    private static readonly IBrush Ouro = Cor("#d4a542");
    private static readonly IPen Borda = Linha("#4a5363");

    private static readonly IBrush Prato = new RadialGradientBrush
    {
        Center = new RelativePoint(.4, .35, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(.4, .35, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(.7, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(.7, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(C("#eef1f6"), 0),
            new GradientStop(C("#9aa1ae"), .6),
            new GradientStop(C("#6b7383"), 1),
        },
    }.ToImmutable();

    protected override void Desenhar(DrawingContext dc)
    {
        var spec = Spec ?? new DiskArtSpec(true, false, false);
        bool hd = spec.HasHdd, ssd = spec.HasSsd, nvme = spec.HasNvme;
        if (!hd && !ssd && !nvme) hd = true; // sem informação: um HD qualquer

        // Deslocamentos a partir do lugar de cada peça no modelo (HD em x 126, SSD em x 24).
        switch (hd, ssd, nvme)
        {
            case (true, false, false): Hd(dc, -55); break;
            case (false, true, false): Ssd(dc, 74); break;
            case (false, false, true): Nvme(dc, 150 - 34 * 1.2 / 2, 10, 1.2); break;
            case (true, true, false): Hd(dc, 0); Ssd(dc, 0); break;
            case (true, false, true): Hd(dc, 0); Nvme(dc, 60, 36, 1); break;
            case (false, true, true): Ssd(dc, 30); Nvme(dc, 192, 30, 1); break;
            default: Hd(dc, 0); Ssd(dc, 0); Nvme(dc, 112, 44, 1); break;
        }
    }

    private void Hd(DrawingContext dc, double dx)
    {
        using var _ = dc.PushTransform(Matrix.CreateTranslation(dx, 0));
        Sombra(dc, 126, 8, 158, 184, 10);
        Retangulo(dc, CaixaHd, null, 126, 8, 158, 184, 10);
        dc.DrawEllipse(Prato, Linha("#6b7383"), new Point(205, 86), 58, 58);
        dc.DrawEllipse(Cor("#c3c9d3"), Linha("#6b7383"), new Point(205, 86), 13, 13);
        dc.DrawLine(new Pen(Cor("#3b4352"), 6, lineCap: PenLineCap.Round), new Point(262, 170), new Point(212, 96));
        dc.DrawEllipse(Cor("#3b4352"), null, new Point(262, 170), 9, 9);
        Texto(dc, HddCaption, 205, 184, Cor("#2a303b"), 9, FontWeight.Bold, 0, 100);
    }

    private void Ssd(DrawingContext dc, double dx)
    {
        using var _ = dc.PushTransform(Matrix.CreateTranslation(dx, 0));
        Sombra(dc, 24, 46, 104, 140, 8);
        Retangulo(dc, CaixaSsd, Borda, 24, 46, 104, 140, 8);
        Retangulo(dc, Cor("#0f1217"), null, 34, 62, 84, 56, 5);
        if (SsdBrand is { Length: > 0 } marca) Texto(dc, marca, 76, 86, CorDestaque, 12, FontWeight.ExtraBold, 0, 76);
        else Texto(dc, "SSD", 76, 88, CorDestaque, 14, FontWeight.ExtraBold, 1, 76);
        Texto(dc, SsdDetail ?? "SATA", 76, 103, Cor("#a8b0bf"), 8.5, FontWeight.Normal, 0, 76);
        Texto(dc, SsdCaption, 76, 168, Cor("#e9eeff"), 10, FontWeight.Bold, 0, 92);

        // Conectores na borda curta (em cima): dados (7 pinos) e energia (15 pinos).
        Retangulo(dc, Cor("#15181d"), Borda, 36, 38, 26, 9, 1.5);
        for (int i = 0; i < 5; i++) Retangulo(dc, Ouro, null, 39 + i * 4.4, 41, 2.6, 4);
        Retangulo(dc, Cor("#15181d"), Borda, 68, 38, 48, 9, 1.5);
        for (int i = 0; i < 10; i++) Retangulo(dc, Ouro, null, 71 + i * 4.4, 41, 2.6, 4);
    }

    // Pente M.2 em pé (34x150): furo do parafuso em cima, controlador, dois chips de memória e os contatos embaixo.
    private void Nvme(DrawingContext dc, double x, double y, double escala)
    {
        using var _ = dc.PushTransform(Matrix.CreateScale(escala, escala) * Matrix.CreateTranslation(x, y));
        Sombra(dc, 0, 0, 34, 150, 3);
        // Placa preta com o meio furo do parafuso em cima e o chanfro dos contatos (chave M).
        var placa = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, 34, 150), 3, 3),
            new EllipseGeometry(new Rect(12, -5, 10, 10)));
        var semChave = new CombinedGeometry(GeometryCombineMode.Exclude, placa,
            new RectangleGeometry(new Rect(7, 141, 3, 10)));
        dc.DrawGeometry(Cor("#0b0c0f"), Linha("#2f3848"), semChave);

        Retangulo(dc, Cor("#15181d"), Linha("#2f3848"), 6, 12, 22, 22, 2);   // controlador
        Retangulo(dc, Cor("#1b1f26"), null, 5, 44, 24, 30, 2);                 // memória
        Retangulo(dc, Cor("#1b1f26"), null, 5, 80, 24, 30, 2);
        dc.DrawLine(new Pen(CorDestaque, 1.6), new Point(4, 118), new Point(30, 118));
        Texto(dc, "NVMe", 17, 130, Cor("#d5dae4"), 7, FontWeight.Bold, .3, 30);

        for (int i = 0; i < 7; i++)
        {
            double gx = 2 + i * 4.4;
            if (gx > 5.5 && gx < 10.5) continue;
            Retangulo(dc, Ouro, null, gx, 141, 2.6, 8);
        }
    }
}
