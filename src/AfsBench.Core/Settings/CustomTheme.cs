using System.Globalization;
using System.Text.RegularExpressions;

namespace AfsBench.Core.Settings;

/// <summary>
/// Cores escolhidas à mão para o ambiente "Personalizado": fundo, texto, três destaques e se a base é clara ou escura.
/// As demais cores (cartão, campo, linha e cinza) saem de <see cref="CustomThemeMath.Derive"/>. Valores são "#rrggbb".
/// </summary>
public sealed record CustomTheme
{
    public static readonly CustomTheme Default = new();

    public string Bg { get; init; } = "#10131a";
    public string Text { get; init; } = "#eef1f8";
    public string A { get; init; } = "#4da3ff";
    public string B { get; init; } = "#ff9a52";
    public string C { get; init; } = "#5ee7a0";
    /// <summary>Base clara (verdadeiro) ou escura (falso): decide o jeito dos cartões e dos controles do Windows.</summary>
    public bool Light { get; init; }

    /// <summary>Cores padrão da base escolhida (fundo, texto e destaques).</summary>
    public static CustomTheme DefaultFor(bool light) => light
        ? new() { Bg = "#eceef3", Text = "#141821", A = "#2f6fe0", B = "#d9531e", C = "#13915a", Light = true }
        : Default;

    /// <summary>Troca por hex válido; o que estiver quebrado volta ao padrão da base.</summary>
    public CustomTheme Normalize()
    {
        var d = DefaultFor(Light);
        return new()
        {
            Bg = CustomThemeMath.CleanHex(Bg, d.Bg),
            Text = CustomThemeMath.CleanHex(Text, d.Text),
            A = CustomThemeMath.CleanHex(A, d.A),
            B = CustomThemeMath.CleanHex(B, d.B),
            C = CustomThemeMath.CleanHex(C, d.C),
            Light = Light,
        };
    }
}

/// <summary>Cores finais do ambiente Personalizado (todas "#rrggbb"), já derivadas e corrigidas para ler bem.</summary>
public sealed record CustomPalette(string Bg, string Card, string Field, string Line, string Muted, string Text, string A, string B, string C);

/// <summary>Contas de cor do ambiente Personalizado: sem Avalonia, para testar de verdade.</summary>
public static partial class CustomThemeMath
{
    public const double MinTextContrast = 4.5;
    public const double MinAccentContrast = 3.0;

    [GeneratedRegex("^#?[0-9a-fA-F]{6}$")]
    private static partial Regex HexRegex();

    public static bool IsHex(string? s) => s is not null && HexRegex().IsMatch(s.Trim());

    /// <summary>"#RRGGBB" em minúsculas, ou o padrão se o texto não for uma cor.</summary>
    public static string CleanHex(string? s, string fallback) =>
        IsHex(s) ? "#" + s!.Trim().TrimStart('#').ToLowerInvariant() : fallback;

    public static (double R, double G, double B) ToRgb(string hex)
    {
        var h = hex.TrimStart('#');
        return (int.Parse(h[0..2], NumberStyles.HexNumber) / 255.0, int.Parse(h[2..4], NumberStyles.HexNumber) / 255.0,
            int.Parse(h[4..6], NumberStyles.HexNumber) / 255.0);
    }

    public static string ToHex(double r, double g, double b) =>
        "#" + Byte(r).ToString("x2") + Byte(g).ToString("x2") + Byte(b).ToString("x2");

    private static byte Byte(double v) => (byte)Math.Clamp((int)Math.Round(v * 255), 0, 255);

    /// <summary>Luminância relativa (WCAG).</summary>
    public static double Luminance(string hex)
    {
        var (r, g, b) = ToRgb(hex);
        static double L(double c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        return 0.2126 * L(r) + 0.7152 * L(g) + 0.0722 * L(b);
    }

    /// <summary>Razão de contraste (WCAG) entre duas cores, de 1 a 21.</summary>
    public static double Contrast(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>Mistura "from" em direção a "to" na proporção t (0 = from, 1 = to).</summary>
    public static string Mix(string from, string to, double t)
    {
        var (a, b) = (ToRgb(from), ToRgb(to));
        return ToHex(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }

    /// <summary>
    /// Clareia ou escurece a cor (mantendo o tom) até o contraste com todos os fundos chegar ao mínimo. Vai para o lado
    /// em que há mais contraste possível; se mesmo assim não chegar, devolve branco ou preto, o que passar.
    /// </summary>
    public static string EnsureContrast(string color, double min, params string[] backgrounds)
    {
        bool Ok(string c) => backgrounds.All(bg => Contrast(c, bg) >= min);
        if (Ok(color))
            return color;
        var (h, s, l) = ToHsl(color);
        var best = new[] { 1.0, 0.0 }.OrderByDescending(end => backgrounds.Min(bg => Contrast(FromHsl(h, s, end), bg))).First();
        var step = best > l ? 0.01 : -0.01;
        for (var x = l + step; x is >= 0 and <= 1; x += step)
        {
            var c = FromHsl(h, s, Math.Clamp(x, 0, 1));
            if (Ok(c))
                return c;
        }
        var extreme = best > 0.5 ? "#ffffff" : "#000000";
        return Ok(extreme) ? extreme : color;
    }

    private static (double H, double S, double L) ToHsl(string hex)
    {
        var (r, g, b) = ToRgb(hex);
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
        if (d == 0)
            return (0, 0, l);
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        var h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h / 6, s, l);
    }

    private static string FromHsl(double h, double s, double l)
    {
        if (s == 0)
            return ToHex(l, l, l);
        var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        var p = 2 * l - q;
        static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            return t < 1.0 / 6 ? p + (q - p) * 6 * t : t < 0.5 ? q : t < 2.0 / 3 ? p + (q - p) * (2.0 / 3 - t) * 6 : p;
        }
        return ToHex(Hue(p, q, h + 1.0 / 3), Hue(p, q, h), Hue(p, q, h - 1.0 / 3));
    }

    /// <summary>
    /// Monta a paleta: cartão, campo, linha e cinza saem do fundo e do texto (proporções fixas); o texto é corrigido
    /// para contraste de pelo menos 4,5 com o fundo e o cartão; os destaques, para pelo menos 3 com o fundo.
    /// Cor quebrada vira o padrão. Se nenhum texto ler bem no cartão (fundo cinza médio), o cartão fica igual ao fundo.
    /// </summary>
    public static CustomPalette Derive(CustomTheme? custom)
    {
        var t = (custom ?? CustomTheme.Default).Normalize();
        var bg = t.Bg;
        var text = EnsureContrast(t.Text, MinTextContrast, bg);

        string Card(bool flat) => flat ? bg : t.Light ? Mix(bg, "#ffffff", 0.6) : Mix(bg, text, 0.05);
        var card = Card(false);
        var fixedText = EnsureContrast(text, MinTextContrast, bg, card);
        if (backgroundsFail(fixedText, bg, card))
        {
            card = Card(true);
            fixedText = EnsureContrast(text, MinTextContrast, bg, card);
        }
        text = fixedText;

        var field = Mix(bg, text, t.Light ? 0.03 : 0.10);
        var line = Mix(bg, text, t.Light ? 0.16 : 0.20);
        var muted = EnsureContrast(Mix(text, bg, 0.38), MinTextContrast, bg, card);
        return new(bg, card, field, line, muted, text,
            EnsureContrast(t.A, MinAccentContrast, bg), EnsureContrast(t.B, MinAccentContrast, bg), EnsureContrast(t.C, MinAccentContrast, bg));

        static bool backgroundsFail(string c, params string[] bgs) => bgs.Any(b => Contrast(c, b) < MinTextContrast);
    }
}
