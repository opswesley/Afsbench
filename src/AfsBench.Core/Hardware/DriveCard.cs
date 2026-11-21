// Adaptado de ResetExplode (MIT): DriveMap.cs (o cartão de cada unidade; o anel fica na tela).
namespace AfsBench.Core.Hardware;

/// <summary>Uma unidade (letra) com o espaço usado e o disco físico dela.</summary>
public sealed record DriveCard(string Letter, string Label, string Kind, string FileSystem, string Disk, long Total, long Free, bool Removable)
{
    public double UsedFraction => Total > 0 ? (double)(Total - Free) / Total : 0;
    public string UsedPercent => $"{UsedFraction * 100:0}%";
    public string Title => string.IsNullOrWhiteSpace(Label) ? Letter : $"{Letter}  {Label}";
    public string Sizes => $"{Fmt(Total - Free)} usados · {Fmt(Free)} livres de {Fmt(Total)}";
    public string Meta => string.Join(" · ", new[] { Kind, FileSystem, Disk }.Where(s => !string.IsNullOrEmpty(s)));
    /// <summary>Ângulo do anel da parte usada (0 a 360).</summary>
    public double UsedSweep => Math.Clamp(UsedFraction, 0, 0.9999) * 360;
    /// <summary>Quase cheia (90% ou mais): o Windows e os jogos ficam lentos.</summary>
    public bool AlmostFull => UsedFraction >= 0.9;

    public static string Fmt(long b)
    {
        double v = b;
        string[] u = ["B", "KB", "MB", "GB", "TB"];
        var i = 0;
        while (v >= 1024 && i < u.Length - 1)
        {
            v /= 1024;
            i++;
        }
        return v.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " " + u[i];
    }
}
