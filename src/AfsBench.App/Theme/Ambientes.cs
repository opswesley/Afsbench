using Avalonia.Media;

namespace AfsBench.App.Theme;

/// <summary>
/// Cores de um ambiente (um modo, claro ou escuro). Os valores são hexadecimais "#rrggbb" ou "#rrggbbaa" como no CSS do modelo (o vidro usa
/// transparência); use Ambientes.ParseHex para virar cor, pois o Avalonia lê 8 dígitos como "#aarrggbb". BackgroundGradient guarda o fundo em degradê no texto do modelo (CSS), para as telas usarem depois;
/// é nulo quando o ambiente usa só a cor lisa. Glass é verdadeiro só no vidro (cartões translúcidos).
/// </summary>
public sealed record AmbientePalette(string Bg, string Card, string Field, string Line, string Muted, string Text,
    string A, string B, string C, string? BackgroundGradient, bool Glass);

/// <summary>Os cinco ambientes de cor, com as cores exatas do modelo (docs/design-salvo/aparencia/ambientes.html).</summary>
public static class Ambientes
{
    public static IReadOnlyList<(string Id, string Name)> All { get; } =
    [
        ("noite", "Noite azul"),
        ("cobre", "Grafite e cobre"),
        ("vidro", "Vidro"),
        ("papel", "Papel e tinta"),
        ("blocos", "Cor por peça"),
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
    };

    /// <summary>Lê "#rrggbb" ou "#rrggbbaa" (ordem do CSS) e devolve a cor certa; o Avalonia leria o alfa no começo.</summary>
    public static Color ParseHex(string hex)
    {
        var h = hex.TrimStart('#');
        return h.Length == 8
            ? Color.FromArgb(Convert.ToByte(h[6..8], 16), Convert.ToByte(h[0..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..6], 16))
            : Color.FromRgb(Convert.ToByte(h[0..2], 16), Convert.ToByte(h[2..4], 16), Convert.ToByte(h[4..6], 16));
    }

    /// <summary>Cores do ambiente no modo pedido. Id desconhecido cai na "noite".</summary>
    public static AmbientePalette Get(string ambiente, bool light)
    {
        var (dark, clara) = Table.TryGetValue(ambiente ?? "", out var p) ? p : Table["noite"];
        return light ? clara : dark;
    }
}
