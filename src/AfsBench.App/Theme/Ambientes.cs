using AfsBench.Core.Settings;
using Avalonia.Media;

namespace AfsBench.App.Theme;

/// <summary>
/// Cores de um ambiente (um modo, claro ou escuro). Os valores são hexadecimais "#rrggbb" ou "#rrggbbaa" como no CSS do modelo (o vidro usa
/// transparência); use Ambientes.ParseHex para virar cor, pois o Avalonia lê 8 dígitos como "#aarrggbb". BackgroundGradient guarda o fundo em degradê no texto do modelo (CSS), para as telas usarem depois;
/// é nulo quando o ambiente usa só a cor lisa. Glass é verdadeiro só no vidro (cartões translúcidos).
/// </summary>
public sealed record AmbientePalette(string Bg, string Card, string Field, string Line, string Muted, string Text,
    string A, string B, string C, string? BackgroundGradient, bool Glass);

/// <summary>
/// Os ambientes de cor: os cinco do modelo (docs/design-salvo/aparencia/ambientes.html), sete temas novos (paletas da galeria de temas) e o
/// "personalizado", cujas cores o usuário escolhe e que saem de <see cref="Custom"/>.
/// </summary>
public static class Ambientes
{
    public static IReadOnlyList<(string Id, string Name)> All { get; } =
    [
        ("noite", "Noite azul"),
        ("cobre", "Grafite e cobre"),
        ("vidro", "Vidro"),
        ("papel", "Papel e tinta"),
        ("blocos", "Cor por peça"),
        ("areia", "Areia do deserto"),
        ("floresta", "Floresta"),
        ("rosaneon", "Rosa neon"),
        ("oceano", "Oceano profundo"),
        ("vinhoeouro", "Vinho e ouro"),
        ("pretopuro", "Preto puro"),
        ("ultravioleta", "Ultravioleta"),
        ("personalizado", "Personalizado"),
    ];

    private static readonly Dictionary<string, (AmbientePalette Dark, AmbientePalette Light)> Table = new()
    {
        ["noite"] = (
            new("#0a1228", "#101b38", "#17244a", "#283766", "#8c9ac4", "#e9eeff", "#3ed6ff", "#ff8a5c", "#7cf0b0",
                "radial-gradient(900px 500px at 12% -10%,#1d3f99 0%,transparent 60%),radial-gradient(700px 400px at 100% 110%,#0f5a6e55 0%,transparent 60%),#0a1228", false),
            new("#e8eef9", "#ffffff", "#f0f4fb", "#cfd8ee", "#56648a", "#0e1938", "#0a8fb8", "#d9531e", "#13915a",
                "radial-gradient(900px 500px at 12% -10%,#c9d9ff 0%,transparent 60%),#e8eef9", false)),
        ["cobre"] = (
            new("#14110e", "#1f1a16", "#29221c", "#3d332b", "#a8957f", "#f4ece3", "#e3874a", "#f2c14e", "#6fc3a8", null, false),
            new("#efe8df", "#fffcf8", "#f6efe6", "#ddcfc0", "#7b6655", "#241a12", "#b85d23", "#a87708", "#2c8a6c", null, false)),
        ["vidro"] = (
            new("#0c0f1a", "#ffffff0b", "#ffffff0f", "#ffffff1f", "#a7adcf", "#f3f4ff", "#b490ff", "#ff8fb1", "#5ee7df",
                "linear-gradient(135deg,#251552 0%,#0d1b3a 45%,#0b3340 100%)", true),
            new("#eef0fb", "#ffffffb8", "#ffffff99", "#1a1f3a1c", "#5c6185", "#151833", "#6b46e5", "#d6336c", "#0d9488",
                "linear-gradient(135deg,#efe7ff 0%,#e6f0ff 50%,#dcf6f3 100%)", true)),
        ["papel"] = (
            new("#191917", "#22221f", "#2b2b27", "#3b3a35", "#a19e93", "#f1efe8", "#6d8cff", "#ff8c42", "#3fc79a", null, false),
            new("#e8e6df", "#fbfaf6", "#f2f0e9", "#d5d1c6", "#6b685e", "#1c1b18", "#2f5bff", "#e8590c", "#0f9d77", null, false)),
        ["blocos"] = (
            new("#0c0d11", "#15171d", "#1c1f27", "#2a2e39", "#8c93a4", "#eef0f6", "#9b7bff", "#ff9a52", "#3fd6c6", null, false),
            new("#eceef3", "#ffffff", "#f3f4f8", "#d8dbe5", "#5e6577", "#141821", "#6a45f0", "#e0661c", "#0d9488", null, false)),
        ["areia"] = (
            new("#1b1a14", "#26241b", "#302d22", "#4a4533", "#b5ab8a", "#f6f1de", "#d8c27a", "#e0714f", "#86bfa8", null, false),
            new("#f1e7cf", "#fffaf0", "#f7eed9", "#e0d1ac", "#766841", "#2b2411", "#94640c", "#b3431f", "#2d7a62", null, false)),
        ["floresta"] = (
            new("#0d1a14", "#14261d", "#1b3126", "#2b4a3a", "#8fb09f", "#e8f5ec", "#5fd38a", "#e8c468", "#7ad0d8", null, false),
            new("#e9f1e8", "#fbfdf9", "#f0f6ee", "#cddccb", "#55705f", "#12261a", "#1f7a46", "#8a600a", "#1b7f8a", null, false)),
        ["rosaneon"] = (
            new("#140a17", "#21102a", "#2b1736", "#4a2557", "#b48cc4", "#fdeefc", "#ff4fd8", "#4df3ff", "#ffe45c", null, false),
            new("#fbeaf6", "#fff8fd", "#fff0fa", "#efc6e3", "#85507a", "#2a0f27", "#c4119c", "#0a7f95", "#8a6800", null, false)),
        ["oceano"] = (
            new("#04171a", "#082428", "#0d3036", "#17474d", "#7fb0b3", "#e3f8f7", "#1fd6c1", "#ff7a66", "#8fb4ff", null, false),
            new("#e3f2f2", "#fbfefe", "#eef8f8", "#bcdcdc", "#46717a", "#0a2327", "#0b7f78", "#c4402b", "#3a5fc2", null, false)),
        ["vinhoeouro"] = (
            new("#1a0b10", "#2a1119", "#35161f", "#55263a", "#c29aa4", "#f9ecee", "#d9a441", "#e0566f", "#8ed1b0", null, false),
            new("#f5e8e8", "#fffafa", "#fbf0f0", "#e6c9cc", "#7a4a54", "#2a0e14", "#8e1b3a", "#86600a", "#2d7a5c", null, false)),
        ["pretopuro"] = (
            new("#000000", "#0b0b0b", "#151515", "#2a2a2a", "#9a9a9a", "#f5f5f5", "#c6ff3d", "#ff3d71", "#3dc9ff", null, false),
            new("#f4f4f4", "#ffffff", "#eeeeee", "#d4d4d4", "#5e5e5e", "#0a0a0a", "#4b7600", "#d4124b", "#0a7aa8", null, false)),
        ["ultravioleta"] = (
            new("#0f0a24", "#19113a", "#221850", "#3b2c7a", "#a99ae0", "#f1edff", "#8b5cff", "#00e5a8", "#ff5ec4", null, false),
            new("#efeaff", "#ffffff", "#f5f1ff", "#d6cbf5", "#5f50a0", "#1b1040", "#5b2fe0", "#00805f", "#bf1a85", null, false)),
    };

    /// <summary>Lê "#rrggbb" ou "#rrggbbaa" (ordem do CSS) e devolve a cor certa; o Avalonia leria o alfa no começo.</summary>
    public static Color ParseHex(string hex)
    {
        var h = hex.TrimStart('#');
        return h.Length == 8
            ? Color.FromArgb(Convert.ToByte(h[6..8], 16), Convert.ToByte(h[0..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..6], 16))
            : Color.FromRgb(Convert.ToByte(h[0..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..6], 16));
    }

    /// <summary>Cores escolhidas à mão para o "personalizado" (o app grava aqui ao abrir e a cada mudança no painel).</summary>
    public static CustomTheme Custom { get; set; } = CustomTheme.Default;

    /// <summary>O "personalizado" tem a própria base clara ou escura: o modo do app não manda nele.</summary>
    public static bool IsCustom(string? ambiente) => ambiente == "personalizado";

    /// <summary>Cores do ambiente no modo pedido. Id desconhecido cai na "noite". No "personalizado" vale a base escolhida, não o modo.</summary>
    public static AmbientePalette Get(string ambiente, bool light)
    {
        if (IsCustom(ambiente))
        {
            var c = CustomThemeMath.Derive(Custom);
            return new(c.Bg, c.Card, c.Field, c.Line, c.Muted, c.Text, c.A, c.B, c.C, null, false);
        }
        var (dark, clara) = Table.TryGetValue(ambiente ?? "", out var p) ? p : Table["noite"];
        return light ? clara : dark;
    }
}
