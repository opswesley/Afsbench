namespace AfsBench.Core.Games;

/// <summary>Cor RGB simples (sem depender da interface), para a capa gerada.</summary>
public readonly record struct Rgb(byte R, byte G, byte B)
{
    /// <summary>Mesma cor multiplicada por um fator (menor que 1 escurece).</summary>
    public Rgb Scale(double f) => new(
        (byte)Math.Clamp(Math.Round(R * f), 0, 255), (byte)Math.Clamp(Math.Round(G * f), 0, 255), (byte)Math.Clamp(Math.Round(B * f), 0, 255));
}

/// <summary>Cores da capa gerada (quando o jogo não tem arte): a do ícone do .exe, ou uma fixa pelo nome.</summary>
public static class CoverColors
{
    /// <summary>Cor estável pelo nome do jogo (o mesmo nome dá sempre a mesma cor), viva mas escura o bastante para texto branco.</summary>
    public static Rgb FromName(string? name)
    {
        // FNV-1a: não usa string.GetHashCode (muda a cada execução).
        uint h = 2166136261;
        foreach (var ch in (name ?? "").Trim().ToLowerInvariant())
            h = (h ^ ch) * 16777619;
        return FromHsl(h % 360, 0.55, 0.38);
    }

    /// <summary>
    /// Cor dominante de um ícone em pixels BGRA: média dos pixels opacos, dando mais peso aos coloridos (cinza e
    /// branco quase não contam). Null quando o ícone é transparente ou sem cor.
    /// </summary>
    public static Rgb? Dominant(byte[] bgra, int width, int height)
    {
        if (width <= 0 || height <= 0 || bgra.Length < width * height * 4)
            return null;
        double r = 0, g = 0, b = 0, total = 0;
        for (var i = 0; i < width * height; i++)
        {
            var o = i * 4;
            var a = bgra[o + 3];
            if (a < 128)
                continue;
            double pb = bgra[o], pg = bgra[o + 1], pr = bgra[o + 2];
            var max = Math.Max(pr, Math.Max(pg, pb));
            var min = Math.Min(pr, Math.Min(pg, pb));
            var sat = max == 0 ? 0 : (max - min) / max;
            // Preto e branco puros não dizem a cor do jogo.
            if (max < 24 || min > 232)
                continue;
            var w = 0.05 + sat * sat;
            r += pr * w; g += pg * w; b += pb * w; total += w;
        }
        if (total <= 0)
            return null;
        return new Rgb((byte)Math.Round(r / total), (byte)Math.Round(g / total), (byte)Math.Round(b / total));
    }

    /// <summary>Deixa a cor boa de fundo para texto branco: nem clara demais nem apagada demais.</summary>
    public static Rgb ForBackground(Rgb c)
    {
        var (h, s, l) = ToHsl(c);
        return FromHsl(h, Math.Clamp(s, 0.35, 0.8), Math.Clamp(l, 0.26, 0.42));
    }

    private static (double H, double S, double L) ToHsl(Rgb c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;
        if (max == min)
            return (0, 0, l);
        var d = max - min;
        var s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        var h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
        return (h * 60, s, l);
    }

    private static Rgb FromHsl(double h, double s, double l)
    {
        h = (h % 360 + 360) % 360 / 360;
        var q = l < 0.5 ? l * (1 + s) : l + s - l * s;
        var p = 2 * l - q;
        static double Hue(double p, double q, double t)
        {
            if (t < 0) t += 1;
            if (t > 1) t -= 1;
            if (t < 1.0 / 6) return p + (q - p) * 6 * t;
            if (t < 0.5) return q;
            if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
            return p;
        }
        return new Rgb((byte)Math.Round(Hue(p, q, h + 1.0 / 3) * 255), (byte)Math.Round(Hue(p, q, h) * 255), (byte)Math.Round(Hue(p, q, h - 1.0 / 3) * 255));
    }
}
