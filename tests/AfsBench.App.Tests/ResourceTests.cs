using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace AfsBench.App.Tests;

[Collection("Headless")]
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

    private static IEnumerable<string> ArquivosDoApp(string padrao)
    {
        var src = Path.Combine(RaizDoRepo(), "src", "AfsBench.App");
        return Directory.EnumerateFiles(src, padrao, SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void Textos_SemTravessao()
    {
        var achados = ArquivosDoApp("*.axaml").Where(f => File.ReadAllText(f).Contains('—')).ToList();
        Assert.True(achados.Count == 0, "Travessão nos textos da tela: " + string.Join(", ", achados.Select(Path.GetFileName)));
    }

    private static string SemComentarios(string xml) => Regex.Replace(xml, "<!--.*?-->", "", RegexOptions.Singleline);

    [Fact]
    public void Tintas_TodasAsChavesUsadasExistem()
    {
        // Definidas: x:Key dos .axaml e Resources["..."] dos .cs. Usadas: StaticResource/DynamicResource nos .axaml e
        // os nomes entre aspas que o código procura (FindResource, TryFindResource e as chaves de cor das peças).
        var definidas = new HashSet<string>();
        foreach (var arq in ArquivosDoApp("*.axaml"))
            foreach (Match m in Regex.Matches(File.ReadAllText(arq), @"x:Key=""([^""]+)"""))
                definidas.Add(m.Groups[1].Value);
        var codigos = ArquivosDoApp("*.cs").Select(File.ReadAllText).ToList();
        foreach (var texto in codigos)
            foreach (Match m in Regex.Matches(texto, @"Resources\[""([^""]+)""\]"))
                definidas.Add(m.Groups[1].Value);

        bool Nosso(string k) => k.StartsWith("Afs.", StringComparison.Ordinal) || k.StartsWith("Icon.", StringComparison.Ordinal)
                                || k.StartsWith("Bench.", StringComparison.Ordinal) || k.StartsWith("Skin.", StringComparison.Ordinal);
        var faltam = new SortedSet<string>();
        foreach (var arq in ArquivosDoApp("*.axaml"))
            foreach (Match m in Regex.Matches(SemComentarios(File.ReadAllText(arq)), @"\{(?:Static|Dynamic)Resource\s+([^\s}]+)\s*\}"))
                if (Nosso(m.Groups[1].Value) && !definidas.Contains(m.Groups[1].Value))
                    faltam.Add(m.Groups[1].Value + " (" + Path.GetFileName(arq) + ")");
        foreach (var texto in codigos)
            foreach (Match m in Regex.Matches(texto, @"""(Afs\.[A-Za-z]+)"""))
                if (!definidas.Contains(m.Groups[1].Value))
                    faltam.Add(m.Groups[1].Value + " (.cs)");
        Assert.True(faltam.Count == 0, "Recursos que ninguém define: " + string.Join(", ", faltam));
    }

    // Abre toda tela e janela do programa com o tema de verdade (Tintas, ícones, Fluent e Rework no nível do
    // Application, como no App.axaml): recurso que sumiu (StaticResource) estoura aqui, antes de o Lucas abrir a tela.
    [Fact]
    public Task Telas_TodasAbremComOTemaDeVerdade() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        var app = Application.Current!;
        var icones = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") };
        var fluent = new FluentTheme();
        var rework = new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") };
        app.Resources.MergedDictionaries.Add(icones);
        app.Styles.Add(fluent);
        app.Styles.Add(rework);
        var tinha = app.Resources.ContainsKey("Afs.Font");
        app.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        try
        {
            var tipos = typeof(AfsBench.App.Views.ShellView).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && t.Namespace is { } ns && ns.StartsWith("AfsBench.App", StringComparison.Ordinal)
                            && (typeof(UserControl).IsAssignableFrom(t) || typeof(Window).IsAssignableFrom(t))
                            && t.GetConstructor(Type.EmptyTypes) is not null)
                .OrderBy(t => t.FullName).ToList();
            Assert.Contains(tipos, t => t.Name == "GpuView");
            Assert.Contains(tipos, t => t.Name == "ShellView");
            Assert.Contains(tipos, t => t.Name == "ToastWindow");
            foreach (var tipo in tipos)
            {
                try
                {
                    var objeto = Activator.CreateInstance(tipo)!;
                    var janela = objeto as Window ?? new Window { Content = objeto, Width = 1200, Height = 800 };
                    janela.Show();
                    Dispatcher.UIThread.RunJobs();
                    janela.Close();
                }
                catch (Exception e) when (e is not Xunit.Sdk.XunitException)
                {
                    throw new InvalidOperationException($"{tipo.Name} não abriu: {e.GetBaseException().Message}", e);
                }
            }
            // O Avalonia não estoura nem avisa no log quando um StaticResource/DynamicResource não acha a chave (o pincel
            // só fica vazio), então confere à parte: toda chave do tema que as telas citam tem de existir no Application.
            foreach (var chave in ChavesDoTemaUsadas())
                Assert.True(app.TryGetResource(chave, app.ActualThemeVariant, out _), $"{chave}: não existe no Application");
        }
        finally
        {
            if (!tinha) app.Resources.Remove("Afs.Font");
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    }), TestContext.Current.CancellationToken);

    // Chaves do tema (Afs.* e Icon.*) citadas pelas telas, pelos controles e pelo código, menos as que a própria tela
    // define (x:Key dentro de Views ou Overlay, ou Resources["..."] no código).
    internal static SortedSet<string> ChavesDoTemaUsadas()
    {
        var locais = new HashSet<string>();
        foreach (var arq in ArquivosDoApp("*.axaml").Where(f => !f.Contains(Path.Combine("AfsBench.App", "Theme")) && !f.EndsWith("App.axaml")))
            foreach (Match m in Regex.Matches(File.ReadAllText(arq), @"x:Key=""([^""]+)"""))
                locais.Add(m.Groups[1].Value);
        var usadas = new SortedSet<string>();
        foreach (var arq in ArquivosDoApp("*.axaml"))
            foreach (Match m in Regex.Matches(SemComentarios(File.ReadAllText(arq)), @"\{(?:Static|Dynamic)Resource\s+((?:Afs|Icon|Skin)\.[^\s}]+)\s*\}"))
                usadas.Add(m.Groups[1].Value);
        foreach (var arq in ArquivosDoApp("*.cs"))
            foreach (Match m in Regex.Matches(File.ReadAllText(arq), @"""((?:Afs\.[A-Za-z]+)|(?:Icon\.[a-z-]+))"""))
                usadas.Add(m.Groups[1].Value);
        usadas.ExceptWith(locais);
        return usadas;
    }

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
