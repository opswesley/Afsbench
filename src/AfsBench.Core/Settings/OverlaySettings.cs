using System.Text.RegularExpressions;

namespace AfsBench.Core.Settings;

public enum FanMode { Automatico, Manual, Desligado }

// Os valores novos ficam no fim: o settings.json guarda o número, então os antigos continuam valendo.
public enum OverlayCorner { SuperiorEsquerdo, SuperiorDireito, InferiorEsquerdo, InferiorDireito, TopoCentro, BaseCentro, MeioEsquerdo, MeioDireito }

public sealed partial record OverlaySettings
{
    public const string DefaultAccent = "#B06BFF";
    public const double MinScale = 0.5, MaxScale = 2.0;

    /// <summary>Modelos que já existem (ids do anexo de modelos). A ordem é a do seletor.</summary>
    public static IReadOnlyList<string> Styles { get; } =
    [
        "grande", "medio", "vidro", "faixa", "gauges", "cyber", "coluna", "placar", "holo", "vitrine", "aneis", "sunset", "fita", "luta", "claro",
        "carbono", "pecas", "capsula", "arco", "rodape", "c3d", "vasas", "aovivo", "torre", "nave", "vidro-placa", "tatico", "bench", "synth", "build",
        // Modelos novos (dezembro de 2026), os que o dono escolheu na galeria.
        "mesa", "terminal", "labquadros", "placacpu", "tendencias", "placarfps", "tickador", "dockicones",
        "aurora",
        // Escondidos até achar o defeito que derruba o programa ao abrir a galeria (nascer, fumaca, polaroide, pilulas: a conferir; geforcelarga: confirmado).
        // "nascer", "fumaca", "polaroide", "pilulas",
        // Segunda galeria (dezembro de 2026).
        "linhatempo", "boletim", "geforcepainel", "geforcefaixa", "ryzenpainel", "ryzenfaixa", "verdevermelho", "radeonpainel", "placaprocunidos", "relatorio", "ficha", "planilha", "placaresportivo", "cartaoglass", "radar",
        "geforcevertical", /* "geforcelarga", */ "radeonvertical", "radeonlarga", "placaciano", "placaambar",
        // Galeria 3 (técnicos de benchmark).
        "tabeladesempenho", "analisadorquadros", "placadetalhe", "cpudetalhe", "sistemacompleto", "monitortendencias", "relatoriocolunas", "faixatecnica", "fichatecnica", "paineldividido", "cartaoresultado", "consoledados", "graficonumeros", "boletimtecnico", "linhatempotec", "mesaestendida",
        "personalizado",
    ];

    /// <summary>Itens do modelo "personalizado" (chaves de <c>OverlayLines.All</c>).</summary>
    public IReadOnlyList<string> CustomItems { get; init; } = AfsBench.Core.Games.OverlayLines.Defaults;

    public bool Enabled { get; init; }
    public string Style { get; init; } = "vidro";
    public IReadOnlyList<string> Favorites { get; init; } = ["vidro", "vidro-placa", "grande", "medio"];
    public string Accent { get; init; } = DefaultAccent;
    public OverlayCorner Corner { get; init; } = OverlayCorner.SuperiorDireito;
    public double Scale { get; init; } = 1.0;
    public FanMode Fans { get; init; } = FanMode.Automatico;
    public int ManualFanPercent { get; init; } = 50;

    /// <summary>Mostrar o nome do jogo nos modelos que têm um lugar para ele (os novos). Ligado de fábrica; dá para esconder.</summary>
    public bool ShowGameName { get; init; } = true;

    /// <summary>Mostrar o logo do AfsBench nos modelos que têm um lugar para ele (os novos). Ligado de fábrica; dá para esconder.</summary>
    public bool ShowLogo { get; init; } = true;

    public OverlaySettings Normalize() => this with
    {
        Style = Styles.Contains(Style) ? Style : "vidro",
        Favorites = (Favorites ?? []).Where(Styles.Contains).Distinct().ToList(),
        Accent = Accent is not null && HexColor().IsMatch(Accent) ? Accent.ToUpperInvariant() : DefaultAccent,
        Corner = Enum.IsDefined(Corner) ? Corner : OverlayCorner.SuperiorDireito,
        Scale = double.IsFinite(Scale) ? Math.Clamp(Scale, MinScale, MaxScale) : 1.0,
        Fans = Enum.IsDefined(Fans) ? Fans : FanMode.Automatico,
        ManualFanPercent = Math.Clamp(ManualFanPercent, 0, 100),
        CustomItems = CustomItems is null ? AfsBench.Core.Games.OverlayLines.Defaults
            : [.. CustomItems.Where(k => AfsBench.Core.Games.OverlayLines.All.Any(i => i.Key == k)).Distinct()],
    };

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColor();
}
