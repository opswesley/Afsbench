using System.Globalization;
using AfsBench.App.Overlay;
using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

/// <summary>
/// Os modelos do overlay com os nÃºmeros mais largos que podem aparecer (mil FPS, 100%, 100 W, 12,5 GB) e nomes compridos de
/// placa e de processador, nas escalas que o dono usa (0,6x, 1,0x) e numa maior: nenhum texto pode passar por cima de outro,
/// por cima da figura da placa, nem sair da caixa onde foi posto. A janela real escala por LayoutTransform, como aqui.
/// </summary>
[Collection("Headless")]
public sealed class OverlayTextTests
{
    private static readonly OverlayData Normal = OverlayDataBuilder.Sample;

    private static readonly OverlayData Grande = OverlayDataBuilder.Sample with
    {
        GpuName = "RX 7900 XTX", CpuName = "RYZEN 9 7950X3D",
        Fps = 1000, FrameTimeMs = 100.0,
        Stats = OverlayDataBuilder.Sample.Stats! with { Min = 999, Average = 1000, Max = 1000, OnePercentLow = 999 },
        GpuTemp = 100, GpuLoad = 100, GpuPower = 100, GpuClock = 2999, GpuHotspot = 110, FanRpm = 3999, FanPercent = 100,
        CpuTemp = 100, CpuLoad = 100, CpuClockGhz = 5.7, RamUsedGb = 12.5, VramUsedGb = 12.5, RamLoad = 100, VramTotalGb = 24,
        Recording = TimeSpan.FromMinutes(125),
    };

    private static readonly OverlayData Longo = Grande with { GpuName = "RTX 4070 TI SUPER", CpuName = "RYZEN THREADRIPPER PRO 7995WX" };

    private static void ComRework(Action corpo) => MachineArtTests.ComTemaDeVerdade(() =>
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
        try { corpo(); }
        finally
        {
            if (!tinha) app.Resources.Remove("Afs.Font");
            app.Styles.Remove(rework);
            app.Styles.Remove(fluent);
            app.Resources.MergedDictionaries.Remove(icones);
        }
    });

    private static string Resumo(string s) => s.Length > 24 ? s[..24] + "..." : s;

    private static Rect Caixa(Visual v, Visual referencia) =>
        v.TransformToVisual(referencia) is { } m ? new Rect(new Point(), v.Bounds.Size).TransformToAABB(m) : default;

    /// <summary>
    /// Onde as letras caem de verdade: só a largura do texto (alinhado como o TextBlock manda) e a altura da linha sem a folga
    /// de cima e de baixo. A caixa do TextBlock inteira dá "mistura" falsa entre um nome comprido e o número ao lado dele.
    /// </summary>
    private static Rect CaixaDoTexto(TextBlock t, Visual referencia)
    {
        if (t.Inlines is { Count: > 0 })
            return Caixa(t, referencia);
        var ft = new FormattedText(t.Text!, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, null);
        if (t.TextWrapping != TextWrapping.NoWrap)
            ft.MaxTextWidth = Math.Max(1, t.Bounds.Width);
        var largura = Math.Min(t.Bounds.Width, ft.Width);
        var x = t.TextAlignment switch
        {
            TextAlignment.Center => (t.Bounds.Width - largura) / 2,
            TextAlignment.Right or TextAlignment.End => t.Bounds.Width - largura,
            _ => 0,
        };
        var altura = Math.Min(t.Bounds.Height, ft.Height);
        var folga = altura * 0.15;
        var local = new Rect(x, folga, largura, Math.Max(1, altura - 2 * folga));
        return t.TransformToVisual(referencia) is { } m ? local.TransformToAABB(m) : default;
    }

    /// <summary>Abre o modelo como a janela do overlay (escala por LayoutTransform) e devolve os problemas de texto.</summary>
    internal static List<string> Conferir(string id, OverlayData dados, double escala, string? salvar = null)
    {
        var vm = new OverlayViewModel();
        vm.Apply(dados, new OverlaySettings { Style = id, Fans = FanMode.Desligado }.Normalize());
        var modelo = OverlayCatalog.Get(id).Create();
        var corpo = new ContentControl { Content = modelo };
        var janela = new Window
        {
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = Brushes.Black,
            DataContext = vm,
            Content = new LayoutTransformControl { LayoutTransform = new ScaleTransform(escala, escala), Child = corpo },
        };
        janela.Styles.Add(new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Overlay/OverlayStyles.axaml") });
        var falhas = new List<string>();
        try
        {
            janela.Show();
            for (var i = 0; i < 3; i++)
            {
                Dispatcher.UIThread.RunJobs();
                janela.UpdateLayout();
            }
            var area = new Rect(0, 0, janela.Bounds.Width, janela.Bounds.Height);
            var textos = modelo.GetVisualDescendants().OfType<TextBlock>()
                .Where(t => t.IsEffectivelyVisible && t.Opacity > 0 && t.Bounds.Width > 0 && t.Bounds.Height > 0 && !string.IsNullOrWhiteSpace(t.Text))
                .Select(t => (T: t, R: CaixaDoTexto(t, janela))).ToList();
            var placas = modelo.GetVisualDescendants().OfType<GpuCard>().Where(p => p.IsEffectivelyVisible).Select(p => Caixa(p, janela)).ToList();
            var tol = 1.0 * escala;

            foreach (var (t, r) in textos)
            {
                // Passou da janela do overlay: o resto some.
                if (r.X < area.X - tol || r.Y < area.Y - tol || r.Right > area.Right + tol || r.Bottom > area.Bottom + tol)
                    falhas.Add($"texto \"{Resumo(t.Text!)}\" sai da janela");
                // O texto nÃ£o cabe na prÃ³pria caixa: sem quebra mais largo que ela, com quebra mais alto que ela.
                if (t.TextTrimming == TextTrimming.None && t.Inlines is not { Count: > 0 })
                {
                    var ft = new FormattedText(t.Text!, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                        new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch), t.FontSize, null);
                    if (t.TextWrapping == TextWrapping.NoWrap ? ft.Width > t.Bounds.Width * 1.05 + 1.5 : (ft.MaxTextWidth = Math.Max(1, t.Bounds.Width)) > 0 && ft.Height > t.Bounds.Height + 2)
                        falhas.Add($"texto \"{Resumo(t.Text!)}\" nÃ£o cabe na caixa dele ({ft.Width:0} em {t.Bounds.Width:0})");
                }
                // Passou do canto de um ancestral que corta.
                foreach (var a in t.GetVisualAncestors().OfType<Control>().TakeWhile(a => !ReferenceEquals(a, janela)))
                    if (a.ClipToBounds && Caixa(a, janela) is { } c && (r.X < c.X - tol || r.Right > c.Right + tol || r.Y < c.Y - tol || r.Bottom > c.Bottom + tol))
                        falhas.Add($"texto \"{Resumo(t.Text!)}\" Ã© cortado por {a.GetType().Name}");
                foreach (var p in placas)
                    if (Intersecao(r, p) > 2 * escala * escala)
                        falhas.Add($"texto \"{Resumo(t.Text!)}\" fica por cima da figura da placa");
            }
            for (var i = 0; i < textos.Count; i++)
                for (var j = i + 1; j < textos.Count; j++)
                    if (Intersecao(textos[i].R, textos[j].R) > 3 * escala * escala)
                        falhas.Add($"texto \"{Resumo(textos[i].T.Text!)}\" se mistura com \"{Resumo(textos[j].T.Text!)}\"");

            if (salvar is not null)
            {
                var (bmp, _) = MachineArtTests.Renderizar(janela, (int)Math.Ceiling(janela.Bounds.Width), (int)Math.Ceiling(janela.Bounds.Height));
                MachineArtTests.Salvar(bmp, salvar);
                bmp.Dispose();
            }
        }
        finally
        {
            janela.Close();
            Dispatcher.UIThread.RunJobs();
        }
        return [.. falhas.Distinct()];
    }

    private static double Intersecao(Rect a, Rect b)
    {
        var i = a.Intersect(b);
        return i.Width <= 0 || i.Height <= 0 ? 0 : i.Width * i.Height;
    }

    [Fact]
    public Task Overlay_TodosOsModelos_TextoNaoSeMisturaNemSaiDaCaixa() => TileTests.Sessao.Dispatch(() => ComRework(() =>
    {
        var falhas = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var entry in OverlayCatalog.All)
            foreach (var escala in new[] { 0.6, 1.0, 1.25 })
                foreach (var (nome, dados) in new[] { ("normal", Normal), ("grande", Grande), ("longo", Longo) })
                    foreach (var f in Conferir(entry.Id, dados, escala,
                                 salvar: nome == "longo" && escala == 1.0 ? $"overlay/{entry.Id}-longo" : null))
                        falhas.Add($"{entry.Name} ({nome}, {escala:0.0}x): {f}");
        Assert.True(falhas.Count == 0, $"{falhas.Count} problema(s) de texto no overlay:\n" + string.Join("\n", falhas.Take(120)));
    }), TestContext.Current.CancellationToken);
}
