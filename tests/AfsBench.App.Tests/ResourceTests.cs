using System.Text.RegularExpressions;

namespace AfsBench.App.Tests;

public class ResourceTests
{
    // Ícones que o visual novo usa (dock, peças, ações e redes). Têm de existir mesmo antes das telas citarem.
    private static readonly string[] IconesObrigatorios =
    [
        "home", "cpu", "thermometer", "gauge", "gamepad", "wrench", "brush", "file-down",
        "memory", "gpu", "disk", "network", "monitor",
        "play", "stop", "save", "download", "refresh", "search", "check", "x", "alert", "shield", "power", "swap",
        "chevron-down", "external", "list", "layers", "repeat", "bolt", "fan", "clock", "hourglass",
        "leaf", "scale", "target", "flame",
        "twitch", "youtube", "tiktok"
    ];

    private static string RaizDoRepo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AfsBench.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Raiz do repositório não encontrada.");
    }

    private static HashSet<string> ChavesDeIcones()
    {
        var caminho = Path.Combine(RaizDoRepo(), "src", "AfsBench.App", "Theme", "Icons.axaml");
        Assert.True(File.Exists(caminho), "Theme/Icons.axaml não existe.");
        var texto = File.ReadAllText(caminho);
        return Regex.Matches(texto, @"x:Key=""(Icon\.[A-Za-z0-9-]+)""").Select(m => m.Groups[1].Value).ToHashSet();
    }

    [Fact]
    public void Icons_TodasAsChavesUsadasExistem()
    {
        var existentes = ChavesDeIcones();

        // Lista fixa do plano.
        foreach (var nome in IconesObrigatorios)
            Assert.Contains("Icon." + nome, existentes);

        // Tudo que as telas e controles citam.
        var src = Path.Combine(RaizDoRepo(), "src", "AfsBench.App");
        var usadas = new HashSet<string>();
        foreach (var pasta in new[] { "Views", "Controls" })
        {
            var dir = Path.Combine(src, pasta);
            if (!Directory.Exists(dir)) continue;
            foreach (var arq in Directory.EnumerateFiles(dir, "*.axaml", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(arq), @"Icon\.[A-Za-z0-9-]+"))
                    usadas.Add(m.Value);
        }
        foreach (var chave in usadas)
            Assert.Contains(chave, existentes);
    }

    [Fact]
    public void Icons_TodosOsCaminhosFicamNaGrade()
    {
        var caminho = Path.Combine(RaizDoRepo(), "src", "AfsBench.App", "Theme", "Icons.axaml");
        var matches = Regex.Matches(File.ReadAllText(caminho),
            @"<StreamGeometry x:Key=""(Icon\.[A-Za-z0-9-]+)"">([^<]+)</StreamGeometry>");
        Assert.True(matches.Count >= IconesObrigatorios.Length);
        foreach (Match m in matches)
        {
            var (minX, minY, maxX, maxY) = LimitesDosPontos(m.Groups[2].Value);
            Assert.True(minX >= -1 && minY >= -1 && maxX <= 25 && maxY <= 25,
                $"{m.Groups[1].Value} fora da grade 24x24: x {minX}..{maxX}, y {minY}..{maxY}");
        }
    }

    // Leitor mínimo de dados de caminho (sem plataforma gráfica): segue o ponto atual, com relativos e absolutos, e
    // devolve os limites dos pontos de chegada e de controle. Basta para pegar um "m" relativo no lugar errado.
    private static (double MinX, double MinY, double MaxX, double MaxY) LimitesDosPontos(string d)
    {
        double x = 0, y = 0, sx = 0, sy = 0;
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        void Ponto(double px, double py)
        {
            minX = Math.Min(minX, px); maxX = Math.Max(maxX, px);
            minY = Math.Min(minY, py); maxY = Math.Max(maxY, py);
        }
        var itens = Regex.Matches(d, @"[A-Za-z]|-?(?:\d+\.?\d*|\.\d+)").Select(t => t.Value).ToList();
        var i = 0;
        var cmd = ' ';
        double Num() => double.Parse(itens[i++], System.Globalization.CultureInfo.InvariantCulture);
        while (i < itens.Count)
        {
            if (char.IsLetter(itens[i][0])) cmd = itens[i++][0];
            var rel = char.IsLower(cmd);
            double ox = rel ? x : 0, oy = rel ? y : 0;
            switch (char.ToUpperInvariant(cmd))
            {
                case 'Z': x = sx; y = sy; continue;
                case 'M':
                    x = ox + Num(); y = oy + Num(); sx = x; sy = y; Ponto(x, y);
                    cmd = rel ? 'l' : 'L'; break;
                case 'L': x = ox + Num(); y = oy + Num(); Ponto(x, y); break;
                case 'H': x = ox + Num(); Ponto(x, y); break;
                case 'V': y = oy + Num(); Ponto(x, y); break;
                case 'C':
                    Ponto(ox + Num(), oy + Num()); Ponto(ox + Num(), oy + Num());
                    x = ox + Num(); y = oy + Num(); Ponto(x, y); break;
                case 'S': case 'Q':
                    Ponto(ox + Num(), oy + Num()); x = ox + Num(); y = oy + Num(); Ponto(x, y); break;
                case 'T': x = ox + Num(); y = oy + Num(); Ponto(x, y); break;
                case 'A':
                    Num(); Num(); Num(); Num(); Num();
                    x = ox + Num(); y = oy + Num(); Ponto(x, y); break;
                default: throw new InvalidOperationException($"Comando de caminho desconhecido: {cmd}");
            }
        }
        return (minX, minY, maxX, maxY);
    }
}
