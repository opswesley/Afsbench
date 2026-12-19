using System.Runtime.InteropServices;
using AfsBench.App.Controls.Art;
using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using AfsBench.App.Views;

namespace AfsBench.App.Tests;

/// <summary>Desenhos da placa-mãe e do notebook do Início: desenham, não ficam vazios, e as variações não quebram.</summary>
[Collection("Headless")]
public class MachineArtTests
{
    // Desenha no tamanho dado (o dobro da área do SVG, para o PNG ficar nítido) e conta os pixels pintados.
    internal static (RenderTargetBitmap Bmp, int Pintados) Renderizar(Control c, int w, int h)
    {
        c.Measure(new Size(w, h));
        c.Arrange(new Rect(0, 0, w, h));
        var bmp = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        bmp.Render(c);
        int stride = w * 4;
        var buffer = new byte[stride * h];
        var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try { bmp.CopyPixels(new PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), buffer.Length, stride); }
        finally { handle.Free(); }
        int pintados = 0;
        for (int i = 3; i < buffer.Length; i += 4) if (buffer[i] > 0) pintados++;
        return (bmp, pintados);
    }

    internal static void Salvar(RenderTargetBitmap bmp, string nome)
    {
        if (Environment.GetEnvironmentVariable("AFSBENCH_SAVEART") != "1") return;
        var pasta = Path.Combine(AcharRaiz(), ".superpowers", "sdd", "2026-11-22-rework-visual", "art");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(pasta, nome + ".png"))!);
        bmp.Save(Path.Combine(pasta, nome + ".png"), new PngBitmapEncoderOptions());
    }

    private static string AcharRaiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !Directory.Exists(Path.Combine(d.FullName, ".git")) && !File.Exists(Path.Combine(d.FullName, ".git")))
            d = d.Parent;
        return d?.FullName ?? AppContext.BaseDirectory;
    }

    private static void Conferir(string nome, Control c, int w, int h)
    {
        var (bmp, pintados) = Renderizar(c, w, h);
        // A placa ocupa quase tudo; o notebook um pouco menos. Pelo menos metade da área tem desenho.
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        Salvar(bmp, nome);
        bmp.Dispose();
    }

    private static IReadOnlyList<BoardSlot> Slots(int n, int usados) =>
        [.. Enumerable.Range(0, n).Select(i => new BoardSlot($"{(char)('A' + i / Math.Max(1, n / 4))}{1 + i % Math.Max(1, n / 4)}", i >= n - usados, i == n - usados))];

    private static readonly BoardArtSpec Lucas = new()
    {
        Cpu = PartArtSpec.Cpu("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz"), CpuColor = "#3d7bff", Socket = "LGA 2011-3",
        Slots = [new("A1", false, false), new("B1", true, true), new("C1", true, true), new("D1", true, true)],
        GpuLabel = "GEFORCE RTX 5060", GpuWidth = "x8", GpuNarrow = true, SataUsed = 2, Usb3InUse = 2, Usb2InUse = 3, Wired = true,
        Chipset = "X99",
    };

    private static void Placas()
    {
        Conferir("placa-mae", new MotherboardArt { Spec = Lucas }, 880, 692);
        Conferir("placa-mae-extras", new MotherboardArt
        {
            Spec = Lucas with { Extras = [new("Elgato HD60", 1), new("Adaptador NVMe", 4)], M2Used = 1 },
        }, 880, 692);
        Conferir("placa-mae-sem-dedicada", new MotherboardArt
        {
            Spec = Lucas with { GpuLabel = null, GpuWidth = null, Usb3InUse = null, Usb2InUse = null, Wired = null, Chipset = null },
        }, 880, 692);
        foreach (var n in new[] { 2, 4, 8 })
            Conferir($"placa-mae-{n}-slots", new MotherboardArt { Spec = Lucas with { Slots = Slots(n, n / 2) } }, 440, 346);
        Conferir("placa-mae-vazia", new MotherboardArt(), 440, 346);
    }

    private static void Notebooks()
    {
        var ryzen = new LaptopArtSpec
        {
            Cpu = PartArtSpec.Cpu("AMD Ryzen 5 5600H with Radeon Graphics"), CpuColor = "#ff7a2f", Resolution = "1920 × 1080", Hz = 120,
            DedicatedLabel = "RTX 3050", Usb3InUse = 1, Battery = 78, Charging = true,
        };
        Conferir("notebook", new LaptopArt { Spec = ryzen }, 840, 640);
        Conferir("notebook-integrada", new LaptopArt
        {
            Spec = ryzen with
            {
                Cpu = PartArtSpec.Cpu("12th Gen Intel(R) Core(TM) i5-1235U"), CpuColor = "#4aa3ff", Hz = 60, DedicatedLabel = null,
                Battery = 54, Charging = false,
            },
        }, 840, 640);
        Conferir("notebook-vazio", new LaptopArt(), 420, 320);
        Assert.Equal("CORE i5", LaptopArt.AdesivoCpu(PartArtSpec.Cpu("12th Gen Intel(R) Core(TM) i5-1235U")));
        Assert.Equal("RYZEN", LaptopArt.AdesivoCpu(PartArtSpec.Cpu("AMD Ryzen 5 5600H")));
    }

    // A tela do Início inteira, com o tema de verdade e os dados de exemplo, na largura de 1920 e de 1366 (a área da
    // página, sem a barra de título e o dock), para comparar com o modelo.
    private static void TelaInicio(string nome, int w, int h, bool laptop = false)
    {
        var vm = laptop
            ? HomeSamples.Vm(HomeSamples.Desktop() with
            {
                Gpus = [new("NVIDIA GeForce RTX 3050 Laptop GPU", null, 4L << 30, "32.0.15.6094", null), new("AMD Radeon(TM) Graphics", null, null, null, null)],
                Cpus = [new("AMD Ryzen 5 5600H with Radeon Graphics", "AuthenticAMD", 6, 12, 3301, null, null, null, null, [])],
                Memory = [new("DIMM 1", 8L << 30, "DDR4", 3200, 3200, null, "M471A1K43DB1", null), new("DIMM 2", 8L << 30, "DDR4", 3200, 3200, null, "HMA81GS6", null)],
                Board = new("LENOVO", "IdeaPad Gaming 3 15ACH6", null, null, null),
            }, HomeSamples.Layout() with { IsLaptop = true, MemorySlots = 2, Network = new("Intel AX200", false, 866_700_000) }, laptop: true)
            : HomeSamples.Vm(layout: HomeSamples.Layout());
        if (laptop)
            vm.Battery = () => [new("Carga atual", "78%"), new("Estado", "Carregando"), new("Desgaste", "14,0%"), new("Ciclos de carga", "212")];
        vm.Refresh();
        while (!vm.SlowRead.IsCompleted) Dispatcher.UIThread.RunJobs();
        Dispatcher.UIThread.RunJobs();
        var snap = HomeSamples.Snapshot();
        for (int i = 0; i < 60; i++)
            vm.Add(snap with { Readings = [.. snap.Readings.Select(r => r with { Value = r.Value + Math.Sin(i / 5.0) * (r.Value > 100 ? 40 : 3) })] });

        var janela = new Window { Width = w, Height = h };
        janela.Bind(Window.BackgroundProperty, janela.GetResourceObservable("Afs.Bg"));
        janela.Styles.Add(new FluentTheme());
        janela.Styles.Add(new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") });
        janela.Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") });
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        // As margens da página no programa (28 à esquerda, 22 à direita).
        janela.Content = new Border { Padding = new Thickness(28, 0, 22, 0), Child = new OverviewView { DataContext = vm } };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var (bmp, pintados) = Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");
        Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
    }

    // O tema de verdade: as tintas do Tintas.axaml pintadas pelo ThemeManager (ambiente "noite", modo escuro),
    // como no programa. As tintas falsas do TestApp saem enquanto isso e voltam no fim, para não mexer nos outros testes.
    internal static void ComTemaDeVerdade(Action desenhar)
    {
        var app = Application.Current!;
        var falsas = app.Resources.Where(kv => kv.Key is string k && k.StartsWith("Afs.", StringComparison.Ordinal)).ToList();
        foreach (var kv in falsas) app.Resources.Remove(kv.Key);
        var tema = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Tintas.axaml") };
        app.Resources.MergedDictionaries.Add(tema);
        var sombras = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Sombras.axaml") };
        app.Resources.MergedDictionaries.Add(sombras);
        var skin = new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Skin.axaml") };
        app.Resources.MergedDictionaries.Add(skin);
        var variante = app.RequestedThemeVariant;
        try
        {
            // Para as imagens do README: AFSBENCH_README=1 desenha no visual que o dono usa (Papel e tinta com a skin Vidro).
            var readme = Environment.GetEnvironmentVariable("AFSBENCH_README") == "1";
            AfsBench.App.Theme.SkinManager.Apply(readme ? "vidro" : "padrao");
            AfsBench.App.Theme.ThemeManager.Apply(readme ? "papel" : "noite", "escuro", systemIsLight: false);
            desenhar();
        }
        finally
        {
            // Volta à skin padrão e tira as chaves "Skin.*" que a troca de skin pôs no Application.
            AfsBench.App.Theme.SkinManager.Apply("padrao");
            foreach (var chave in app.Resources.Keys.OfType<string>().Where(k => k.StartsWith("Skin.", StringComparison.Ordinal)).ToList())
                app.Resources.Remove(chave);
            app.Resources.MergedDictionaries.Remove(skin);
            app.Resources.MergedDictionaries.Remove(tema);
            app.Resources.MergedDictionaries.Remove(sombras);
            foreach (var kv in falsas) app.Resources[kv.Key] = kv.Value;
            app.RequestedThemeVariant = variante;
        }
    }

    [Fact]
    public Task Inicio_RenderizaNasDuasLarguras() => TileTests.Sessao.Dispatch(() => ComTemaDeVerdade(() =>
    {
        TelaInicio("inicio-1920", 1920, 1040);
        TelaInicio("inicio-1366", 1366, 768);
        TelaInicio("inicio-notebook-1600", 1600, 1000, laptop: true);
    }), TestContext.Current.CancellationToken);

    [Fact]
    public Task Desenhos_PlacaMaeENotebook() => TileTests.Sessao.Dispatch(() =>
    {
        Placas();
        Notebooks();
    }, TestContext.Current.CancellationToken);
}
