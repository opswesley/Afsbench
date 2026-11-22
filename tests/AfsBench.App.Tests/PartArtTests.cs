using System.Runtime.InteropServices;
using AfsBench.App.Controls.Art;
using AfsBench.Core.Presentation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace AfsBench.App.Tests;

[Collection("Headless")]
public class PartArtTests
{
    private const int W = 300, H = 200;

    // Desenha o controle num bitmap de 300x200 e devolve quantos pixels não ficaram transparentes.
    private static (RenderTargetBitmap bmp, int pintados) Renderizar(Control c)
    {
        c.Measure(new Size(W, H));
        c.Arrange(new Rect(0, 0, W, H));
        var bmp = new RenderTargetBitmap(new PixelSize(W, H), new Vector(96, 96));
        bmp.Render(c);

        int stride = W * 4;
        var buffer = new byte[stride * H];
        var h = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try { bmp.CopyPixels(new PixelRect(0, 0, W, H), h.AddrOfPinnedObject(), buffer.Length, stride); }
        finally { h.Free(); }

        int pintados = 0;
        for (int i = 3; i < buffer.Length; i += 4) if (buffer[i] > 0) pintados++;
        return (bmp, pintados);
    }

    private static void Conferir(string nome, Control c, bool salvar = false)
    {
        var (bmp, pintados) = Renderizar(c);
        // Pelo menos 5% da área tem desenho.
        Assert.True(pintados > W * H / 20, $"{nome}: só {pintados} pixels pintados");
        if (salvar && Environment.GetEnvironmentVariable("AFSBENCH_SAVEART") == "1")
        {
            var pasta = Path.Combine(AcharRaiz(), ".superpowers", "sdd", "2026-11-22-rework-visual", "art");
            Directory.CreateDirectory(pasta);
            bmp.Save(Path.Combine(pasta, nome + ".png"), new PngBitmapEncoderOptions());
        }
        bmp.Dispose();
    }

    private static string AcharRaiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "AfsBench.slnx")) && !Directory.Exists(Path.Combine(d.FullName, ".git")))
            d = d.Parent;
        return d?.FullName ?? AppContext.BaseDirectory;
    }

    private static readonly IBrush Roxo = new ImmutableSolidColorBrush(Color.Parse("#9B7BFF"));
    private static readonly IBrush Verde = new ImmutableSolidColorBrush(Color.Parse("#3FD6C6"));
    private static readonly IBrush Laranja = new ImmutableSolidColorBrush(Color.Parse("#FF9A52"));
    private static readonly IBrush Azul = new ImmutableSolidColorBrush(Color.Parse("#5C9DFF"));

    private static void TodosOsDesenhos()
    {
        var xeon = PartArtSpec.Cpu("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz");
        Conferir("cpu", new CpuArt { Spec = xeon, Accent = Roxo, Detail = "3.20 GHz, LGA 2011-3" }, salvar: true);
        foreach (var estilo in Enum.GetValues<CpuStyle>())
            Conferir($"cpu-{estilo}", new CpuArt { Spec = xeon with { Style = estilo }, Accent = Roxo });
        Conferir("cpu-semspec", new CpuArt());

        var pentes = new[] { "TEAM 8 GB DDR4", "RISE MODE 8 GB DDR4", "RISE MODE 8 GB DDR4" };
        Conferir("ram", new RamArt { Spec = new RamArtSpec(pentes, false), Accent = Verde }, salvar: true);
        Conferir("ram-sodimm", new RamArt { Spec = new RamArtSpec(pentes[..2], true), Accent = Verde });
        Conferir("ram-quatro", new RamArt { Spec = new RamArtSpec([.. pentes, "X"], false), Accent = Verde });
        Conferir("ram-vazia", new RamArt { Spec = new RamArtSpec([], false) });

        var rtx = PartArtSpec.Gpu("NVIDIA GeForce RTX 5060", 8L << 30);
        Conferir("gpu", new GpuArt { Spec = rtx, Accent = Laranja }, salvar: true);
        Conferir("gpu-3", new GpuArt { Spec = rtx with { Fans = 3 }, Accent = Laranja });
        Conferir("gpu-integrada", new GpuArt { Spec = rtx with { Integrated = true }, Accent = Laranja });
        Conferir("gpu-semspec", new GpuArt());

        Conferir("disk", new DiskArt
        {
            Spec = new DiskArtSpec(true, true, false), Accent = Azul,
            SsdBrand = "GIGABYTE", SsdDetail = "SSD 480 GB, SATA", SsdCaption = "C: sistema", HddCaption = "Z: Seagate 2 TB",
        }, salvar: true);
        foreach (var hd in new[] { false, true })
        foreach (var ssd in new[] { false, true })
        foreach (var nvme in new[] { false, true })
            Conferir($"disk-{hd}-{ssd}-{nvme}", new DiskArt { Spec = new DiskArtSpec(hd, ssd, nvme), Accent = Azul });
    }

    private static void Gpu_GiraSoNaTelaEComSpinning()
    {
        var gpu = new GpuArt { Spec = PartArtSpec.Gpu("NVIDIA GeForce RTX 5060", 8L << 30), Spinning = true };
        Assert.False(gpu.Girando); // fora da tela não gira

        var janela = new Window { Content = gpu, Width = 300, Height = 200 };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.True(gpu.Girando);

        gpu.Spinning = false;
        Assert.False(gpu.Girando);
        gpu.Spinning = true;
        Assert.True(gpu.Girando);

        janela.Content = null; // saiu da tela: o timer para
        Dispatcher.UIThread.RunJobs();
        Assert.False(gpu.Girando);
        janela.Close();
    }

    // Girando, cada quadro redesenha: o nome da placa não pode ser montado de novo a cada quadro.
    private static void Gpu_NaoRemontaTextoACadaQuadro()
    {
        var gpu = new GpuArt { Spec = PartArtSpec.Gpu("NVIDIA GeForce RTX 5060", 8L << 30), Accent = Laranja };
        for (int i = 0; i < 5; i++) Renderizar(gpu).bmp.Dispose();
        Assert.Equal(1, gpu.TextosGuardados);
        gpu.Accent = Azul; // cor nova: os textos guardados são jogados fora
        Assert.Equal(0, gpu.TextosGuardados);
    }

    [Fact]
    public Task Desenhos_RenderizamTodasAsVariacoes() => TileTests.Sessao.Dispatch(() =>
    {
        // O TestApp desenha com o Skia de verdade (ver TileTests), então os pixels conferidos aqui são reais.
        TodosOsDesenhos();
        Gpu_GiraSoNaTelaEComSpinning();
        Gpu_NaoRemontaTextoACadaQuadro();
    }, TestContext.Current.CancellationToken);
}
