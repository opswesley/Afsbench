namespace AfsBench.Core.Games;

/// <summary>Amplia ícones pequenos com suavização (em vez de quadradinhos), em pixels BGRA pré-multiplicados.</summary>
public static class IconScaler
{
    /// <summary>
    /// Amplia para o lado pedido por interpolação bicúbica (Catmull-Rom), só quando o ícone é menor. O canal alfa
    /// vai junto (pré-multiplicado, então a borda não ganha halo). Devolve a mesma imagem se já é grande.
    /// </summary>
    public static (int Width, int Height, byte[] Bgra) Upscale(int width, int height, byte[] bgra, int target)
    {
        if (width <= 0 || height <= 0 || bgra.Length < width * height * 4 || Math.Max(width, height) >= target)
            return (width, height, bgra);
        var scale = (double)target / Math.Max(width, height);
        int nw = Math.Max(1, (int)Math.Round(width * scale)), nh = Math.Max(1, (int)Math.Round(height * scale));
        var outBytes = new byte[nw * nh * 4];
        var wx = new double[4];
        var wy = new double[4];
        for (var y = 0; y < nh; y++)
        {
            var sy = (y + 0.5) / scale - 0.5;
            var iy = (int)Math.Floor(sy);
            Weights(sy - iy, wy);
            for (var x = 0; x < nw; x++)
            {
                var sx = (x + 0.5) / scale - 0.5;
                var ix = (int)Math.Floor(sx);
                Weights(sx - ix, wx);
                for (var c = 0; c < 4; c++)
                {
                    double acc = 0;
                    for (var j = 0; j < 4; j++)
                    {
                        var py = Math.Clamp(iy - 1 + j, 0, height - 1);
                        for (var i = 0; i < 4; i++)
                        {
                            var px = Math.Clamp(ix - 1 + i, 0, width - 1);
                            acc += bgra[(py * width + px) * 4 + c] * wx[i] * wy[j];
                        }
                    }
                    outBytes[(y * nw + x) * 4 + c] = (byte)Math.Clamp((int)Math.Round(acc), 0, 255);
                }
                // Pré-multiplicado: cor nunca passa do alfa.
                var a = outBytes[(y * nw + x) * 4 + 3];
                for (var c = 0; c < 3; c++)
                    if (outBytes[(y * nw + x) * 4 + c] > a)
                        outBytes[(y * nw + x) * 4 + c] = a;
            }
        }
        return (nw, nh, outBytes);
    }

    private static void Weights(double t, double[] w)
    {
        // Catmull-Rom (a = -0,5).
        double t2 = t * t, t3 = t2 * t;
        w[0] = -0.5 * t3 + t2 - 0.5 * t;
        w[1] = 1.5 * t3 - 2.5 * t2 + 1;
        w[2] = -1.5 * t3 + 2 * t2 + 0.5 * t;
        w[3] = 0.5 * t3 - 0.5 * t2;
    }

    /// <summary>A imagem (BGRA pré-multiplicado) tem algum pixel transparente: logo/PNG com fundo transparente.</summary>
    public static bool HasTransparency(int width, int height, byte[] bgra)
    {
        var n = Math.Min(bgra.Length / 4, width * height);
        var transparent = 0;
        for (var i = 0; i < n; i++)
            if (bgra[i * 4 + 3] < 250)
                transparent++;
        // Mais de 2% dos pixels: ignora a pontinha suave de borda arredondada.
        return transparent > n / 50;
    }
}
