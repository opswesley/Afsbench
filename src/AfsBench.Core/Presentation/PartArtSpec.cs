using System.Text.RegularExpressions;

namespace AfsBench.Core.Presentation;

/// <summary>Jeito do desenho do processador.</summary>
public enum CpuStyle { Aluminio, IntelCore, Ryzen, Generico }

/// <summary>Fabricante da placa de vídeo, para o desenho.</summary>
public enum GpuVendor { Nvidia, Amd, Intel, Generico }

/// <summary>O que vai escrito no processador desenhado.</summary>
public record CpuArtSpec(string Brand, string Model, CpuStyle Style);

/// <summary>O que o desenho da placa de vídeo precisa: o nome, quantas ventoinhas e se é integrada.</summary>
public record GpuArtSpec(string Label, GpuVendor Vendor, int Fans, bool Integrated);

/// <summary>Um pente desenhado para cada rótulo. SoDimm é o pente curto de notebook.</summary>
public record RamArtSpec(IReadOnlyList<string> Labels, bool SoDimm);

/// <summary>Quais discos aparecem no desenho.</summary>
public record DiskArtSpec(bool HasHdd, bool HasSsd, bool HasNvme);

/// <summary>Monta as specs dos desenhos a partir do nome que o Windows dá para a peça.</summary>
public static class PartArtSpec
{
    private static readonly string[] Integradas = ["Graphics", "Iris", "UHD", "Vega", "Radeon(TM) Graphics"];
    private static readonly string[] TresVentoinhas = ["4080", "4090", "5080", "5090", "7900"];

    public static CpuArtSpec Cpu(string? name)
    {
        string limpo = Limpar(name);
        if (limpo.Length == 0) return new CpuArtSpec("CPU", "", CpuStyle.Generico);

        // Tira o "@ 3.20GHz", o "8-Core", a geração e as palavras que não ajudam.
        limpo = Regex.Replace(limpo, @"@.*$", "");
        limpo = Regex.Replace(limpo, @"\b\S+-Core\b", "", RegexOptions.IgnoreCase);
        limpo = Regex.Replace(limpo, @"\b\d+(st|nd|rd|th) Gen\b", "", RegexOptions.IgnoreCase);
        limpo = Regex.Replace(limpo, @"\bwith Radeon.*$", "", RegexOptions.IgnoreCase);
        limpo = Regex.Replace(limpo, @"\b(CPU|Processor)\b", "", RegexOptions.IgnoreCase);
        limpo = Espacos(limpo);

        if (Tem(limpo, "Xeon")) return new CpuArtSpec("XEON", SemPalavras(limpo, "Intel", "Xeon"), CpuStyle.Aluminio);
        if (Tem(limpo, "Ryzen")) return new CpuArtSpec("RYZEN", SemPalavras(limpo, "AMD", "Ryzen"), CpuStyle.Ryzen);
        if (Tem(limpo, "Core")) return new CpuArtSpec("CORE", SemPalavras(limpo, "Intel", "Core"), CpuStyle.IntelCore);

        string marca = Tem(limpo, "Intel") ? "INTEL" : Tem(limpo, "AMD") ? "AMD" : limpo.Split(' ')[0].ToUpperInvariant();
        string modelo = SemPalavras(limpo, "Intel", "AMD");
        if (modelo.Equals(marca, StringComparison.OrdinalIgnoreCase)) modelo = "";
        return new CpuArtSpec(marca, modelo, CpuStyle.Generico);
    }

    public static GpuArtSpec Gpu(string? name, long? vramBytes)
    {
        string nome = name?.Trim() ?? "";
        // Arc A/B com número e RX Vega 56/64 são placas dedicadas, mesmo com "Graphics" ou "Vega" no nome.
        bool dedicada = Regex.IsMatch(nome, @"\bArc\b.*\b[AB]\d{3}\b", RegexOptions.IgnoreCase)
                        || Regex.IsMatch(nome, @"\bRX\s+Vega\s+(56|64)\b", RegexOptions.IgnoreCase);
        bool integrada = !dedicada && (Integradas.Any(p => nome.Contains(p, StringComparison.OrdinalIgnoreCase))
                         || vramBytes is null or <= 0);
        int ventoinhas = TresVentoinhas.Any(m => nome.Contains(m, StringComparison.Ordinal)) ? 3 : 2;

        GpuVendor fabricante =
            Tem(nome, "NVIDIA") || Tem(nome, "GeForce") || Tem(nome, "Quadro") ? GpuVendor.Nvidia
            : Tem(nome, "AMD") || Tem(nome, "Radeon") ? GpuVendor.Amd
            : Tem(nome, "Intel") || Tem(nome, "Arc") || Tem(nome, "Iris") || Tem(nome, "UHD") ? GpuVendor.Intel
            : GpuVendor.Generico;

        // "NVIDIA GeForce RTX 5060" vira "GEFORCE RTX 5060", como vem escrito na placa.
        string rotulo = SemPalavras(Limpar(nome), "NVIDIA", "AMD", "Intel").ToUpperInvariant();
        return new GpuArtSpec(rotulo, fabricante, ventoinhas, integrada);
    }

    // Tira (R), (TM) e espaços sobrando.
    private static string Limpar(string? s) =>
        Espacos(Regex.Replace(s ?? "", @"\((R|TM|C)\)", "", RegexOptions.IgnoreCase));

    private static string Espacos(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    private static bool Tem(string s, string palavra) =>
        Regex.IsMatch(s, $@"\b{Regex.Escape(palavra)}\b", RegexOptions.IgnoreCase);

    private static string SemPalavras(string s, params string[] palavras)
    {
        foreach (var p in palavras)
            s = Regex.Replace(s, $@"\b{Regex.Escape(p)}\b", "", RegexOptions.IgnoreCase);
        return Espacos(s);
    }
}
