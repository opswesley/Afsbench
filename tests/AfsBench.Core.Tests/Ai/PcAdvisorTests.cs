using AfsBench.Core.Ai;
using AfsBench.Core.Hardware;
using Xunit;

namespace AfsBench.Core.Tests.Ai;

public class PcAdvisorTests
{
    private const long Gb = 1L << 30;

    private static HardwareInventory Inv(CpuInfo[]? cpus = null, MemoryModule[]? mem = null, GpuInfo[]? gpus = null, DiskInfo[]? disks = null, MonitorInfo[]? mon = null) =>
        new(DateTimeOffset.Now, null!, null!, cpus ?? [], mem ?? [], disks ?? [], gpus ?? [], mon ?? []);

    private static MemoryModule Ram(int gb, int speed = 3200, int? conf = null, string type = "DDR4") =>
        new("DIMM", gb * Gb, type, speed, conf ?? speed, null, null, null);

    private static CpuInfo Cpu(int cores, params string[] sets) => new("CPU", null, cores, cores * 2, null, null, null, null, null, sets);

    [Fact]
    public void Memoria_UmPente_XmpDesligado_ECapacidadeBaixa()
    {
        var tips = PcAdvisor.Advise(Inv(mem: [Ram(8, speed: 3200, conf: 2133)]));
        Assert.Contains(tips, t => t.Contains("Só 8 GB"));
        Assert.Contains(tips, t => t.Contains("1 pente") && t.Contains("canal único"));
        Assert.Contains(tips, t => t.Contains("XMP"));
    }

    [Fact]
    public void Memoria_TresPentesEPentesDiferentes()
    {
        var tips = PcAdvisor.Advise(Inv(mem: [Ram(8), Ram(8), Ram(16, speed: 2666)]));
        Assert.Contains(tips, t => t.Contains("3 pentes"));
        Assert.Contains(tips, t => t.Contains("pentes de memória são diferentes"));
    }

    [Fact]
    public void Memoria_32GbEmDoisPentesIguais_NaoReclamaDeNada()
    {
        Assert.Empty(PcAdvisor.Advise(Inv(mem: [Ram(16), Ram(16)], cpus: [Cpu(8, "AVX2")])));
    }

    [Fact]
    public void Cpu_SemAvx2_AvisaQueNaoRoda_ESemInfoNaoAvisaNada()
    {
        Assert.Contains(PcAdvisor.Advise(Inv(cpus: [Cpu(4, "AVX")])), t => t.Contains("não tem AVX2"));
        Assert.Empty(PcAdvisor.Advise(Inv(cpus: [Cpu(8)])));
    }

    [Theory]
    [InlineData("NVIDIA GeForce GTX 1060 6GB", PcAdvisor.PortGpu.TooOld)]
    [InlineData("AMD Radeon RX 580 Series", PcAdvisor.PortGpu.TooOld)]
    [InlineData("AMD Radeon RX 5700 XT", PcAdvisor.PortGpu.TooOld)]
    [InlineData("AMD Radeon RX 7800 XT", PcAdvisor.PortGpu.Experimental)]
    [InlineData("NVIDIA GeForce RTX 5060", PcAdvisor.PortGpu.Ok)]
    [InlineData("NVIDIA GeForce RTX 2060 SUPER", PcAdvisor.PortGpu.Ok)]
    [InlineData("NVIDIA GeForce RTX 2060", PcAdvisor.PortGpu.Marginal)]
    [InlineData("NVIDIA GeForce RTX 3050", PcAdvisor.PortGpu.Marginal)]
    [InlineData("NVIDIA GeForce RTX 3050 Ti Laptop GPU", PcAdvisor.PortGpu.Marginal)]
    [InlineData("Intel(R) Arc(TM) A750 Graphics", PcAdvisor.PortGpu.IntelArc)]
    [InlineData("Intel(R) UHD Graphics 630", PcAdvisor.PortGpu.Unknown)]
    public void PlacaDeVideo_Classificacao(string name, PcAdvisor.PortGpu expected) => Assert.Equal(expected, PcAdvisor.GpuClass(name));

    [Fact]
    public void Disco_HdAvisa_EMonitorQueAceitaMaisHzAvisa()
    {
        var tips = PcAdvisor.Advise(Inv(
            disks: [new DiskInfo("HD", null, 1000 * Gb, "HDD", "SATA", null, null, null, null)],
            mon: [new MonitorInfo(null, null, null, 1920, 1080, 60, 75, null)]));
        Assert.Contains(tips, t => t.Contains("é HD"));
        Assert.Contains(tips, t => t.Contains("60 Hz") && t.Contains("75 Hz"));
    }

    [Fact]
    public void LinhaDosPorts_MencionaCpuGpuERam_ESemInventarioFicaVazia()
    {
        var line = PcAdvisor.PortsLine(Inv(cpus: [Cpu(8, "AVX2")], gpus: [new GpuInfo("NVIDIA GeForce RTX 5060", null, 8 * Gb, null, null)], mem: [Ram(16), Ram(16)]));
        Assert.Contains("com AVX2", line);
        Assert.Contains("RTX 5060", line);
        Assert.Contains("32 GB em 2 pente", line);
        Assert.Equal("", PcAdvisor.PortsLine(null));
    }

    [Fact]
    public void Conhecimento_PortsSoEntraQuandoOAssuntoApareceE_ManualSempre()
    {
        Assert.Contains("COMO O AFSBENCH FUNCIONA", AiKnowledge.For("por que meu fps caiu?"));
        Assert.DoesNotContain("PORTS NÃO OFICIAIS", AiKnowledge.For("por que meu fps caiu?"));
        Assert.Contains("PORTS NÃO OFICIAIS", AiKnowledge.For("meu pc roda gta 6?"));
        Assert.Contains("PORTS NÃO OFICIAIS", AiKnowledge.For("roda GTA VI?"));
        Assert.DoesNotContain("PORTS NÃO OFICIAIS", AiKnowledge.For("o cyberpunk roda no meu pc?"));
        Assert.DoesNotContain("http", AiKnowledge.Gta6Ports);
    }

    [Fact]
    public void Ports_PcBom_Roda()
    {
        var v = PcAdvisor.PortsCheck(Inv(cpus: [Cpu(8, "AVX2")], gpus: [new GpuInfo("NVIDIA GeForce RTX 4070", null, 12 * Gb, null, null)], mem: [Ram(16), Ram(16)]))!;
        Assert.Contains("roda os ports", v.Overall);
        Assert.DoesNotContain("NÃO", v.Overall);
        Assert.Equal(3, v.Lines.Count);
    }

    [Fact]
    public void Ports_GtxOuSemAvx2_NaoRoda_EMemoria16FicaNoLimite()
    {
        Assert.Contains("NÃO roda", PcAdvisor.PortsCheck(Inv(cpus: [Cpu(8, "AVX2")], gpus: [new GpuInfo("NVIDIA GeForce GTX 1060 6GB", null, 6 * Gb, null, null)], mem: [Ram(16), Ram(16)]))!.Overall);
        Assert.Contains("NÃO roda", PcAdvisor.PortsCheck(Inv(cpus: [Cpu(4, "AVX")], gpus: [new GpuInfo("NVIDIA GeForce RTX 4070", null, 12 * Gb, null, null)], mem: [Ram(16), Ram(16)]))!.Overall);
        Assert.Contains("no limite", PcAdvisor.PortsCheck(Inv(cpus: [Cpu(8, "AVX2")], gpus: [new GpuInfo("NVIDIA GeForce RTX 4070", null, 12 * Gb, null, null)], mem: [Ram(16)]))!.Overall);
    }

    [Fact]
    public void Ports_NotebookComIntegradaEDedicada_ValeADedicada_ESemPecasFicaNulo()
    {
        var v = PcAdvisor.PortsCheck(Inv(cpus: [Cpu(8, "AVX2")], gpus: [new GpuInfo("Intel(R) UHD Graphics 630", null, Gb, null, null), new GpuInfo("NVIDIA GeForce RTX 4060 Laptop GPU", null, 8 * Gb, null, null)], mem: [Ram(16), Ram(16)]))!;
        Assert.Contains(v.Lines, l => l.Contains("RTX 4060"));
        Assert.Null(PcAdvisor.PortsCheck(null));
        Assert.Null(PcAdvisor.PortsCheck(Inv()));
    }

    [Fact]
    public void ContextoExtra_SoVemQuandoAPerguntaPede()
    {
        var inv = Inv(cpus: [Cpu(8, "AVX2")], gpus: [new GpuInfo("NVIDIA GeForce RTX 4070", null, 12 * Gb, null, null)], mem: [Ram(8)]);
        Assert.Equal("", AiContext.Extra(inv, "oi, tudo bem?"));
        Assert.Contains("ports de GTA VI", AiContext.Extra(inv, "meu pc roda GTA VI?"));
        var up = AiContext.Extra(inv, "qual upgrade vale a pena?");
        Assert.Contains("Observação do AfsBench", up);
        Assert.DoesNotContain("ports de GTA VI", up);
    }

    [Fact]
    public void Contexto_TrazMarcaEModeloDosPentesDeMemoria_SemSerial()
    {
        var inv = Inv(mem: [new MemoryModule("DIMM_A1", 8 * Gb, "DDR4", 3200, 2667, "Kingston", "KHX3200C16D4/8GX", "SERIAL-SECRETO-123")]);
        var ctx = AiContext.Build(inv, null, null, []);
        Assert.Contains("Pente de memória: 8 GB DDR4 de 3200 MT/s, rodando a 2667 MT/s, marca Kingston, modelo KHX3200C16D4/8GX", ctx);
        Assert.DoesNotContain("SERIAL-SECRETO", ctx);
    }

    [Fact]
    public void Tidy_SeparaBlocoUnicoEmParagrafos_ETiraMarkdown_EMantemTextoJaFormatado()
    {
        var bloco = "E aí! Seu processador está a 53 graus e a placa de vídeo a 48 graus, tudo tranquilo agora. O monitor está em 60 Hz, mas aceita 75 Hz. " +
                    "Vale aumentar isso nas configurações do Windows para ver o jogo mais fluido. Se quiser, eu abro a tela para você conferir os sensores ao vivo.";
        var t = AiFormat.Tidy("**" + bloco + "**");
        Assert.DoesNotContain("**", t);
        Assert.StartsWith("E aí!\n\n", t);
        Assert.True(t.Split("\n\n").Length >= 3);
        var pronto = "Oi!\n\nTudo bem por aqui.\n- item um\n- item dois";
        Assert.Equal(pronto, AiFormat.Tidy(pronto));
        Assert.Equal("curto", AiFormat.Tidy("curto"));
    }

    [Fact]
    public void AcoesNovas_RedeDnsDrivers_Existem_ETrocaDeDnsEInstalacaoPedemConfirmacaoDupla()
    {
        foreach (var id in new[] { "aplicar_dns_melhor", "voltar_dns", "instalar_driver_video" })
        {
            var a = AiActions.Find(id)!;
            Assert.True(a.NeedsConfirm && a.ChangesPc, id);
        }

        foreach (var id in new[] { "testar_rede", "testar_dns", "verificar_driver_video", "abrir_suporte_placa_mae", "abrir_rede", "abrir_drivers" })
            Assert.False(AiActions.Find(id)!.NeedsConfirm, id);
    }
}
