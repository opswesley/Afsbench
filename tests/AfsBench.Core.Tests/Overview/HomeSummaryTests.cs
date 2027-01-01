using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;

namespace AfsBench.Core.Tests.Overview;

public sealed class HomeSummaryTests
{
    private static MemoryModule Stick(string slot, int rated = 3200, int now = 3200, int gb = 8) =>
        new(slot, (long)gb << 30, "DDR4", rated, now, null, null, null);

    [Fact]
    public void Slots_X99ComTresPentes_A1Vazio()
    {
        var s = HomeSummary.Slots([Stick("DIMM_B1", 3200, 2400), Stick("DIMM_C1", 2667, 2400), Stick("DIMM_D1", 2667, 2400)], 4);
        Assert.Equal(["A1", "B1", "C1", "D1"], s.Select(x => x.Label));
        Assert.False(s[0].Used);
        Assert.Equal(0.75, s[1].Fill);
        Assert.True(s[1].Slow);
    }

    [Fact]
    public void Slots_PlacaComum_DoisPorCanal()
    {
        var s = HomeSummary.Slots([Stick("DIMM_A2"), Stick("DIMM_B2")], 4);
        Assert.Equal(["A1", "A2", "B1", "B2"], s.Select(x => x.Label));
        Assert.Equal([false, true, false, true], s.Select(x => x.Used));
        Assert.False(s[1].Slow);
    }

    [Fact]
    public void Slots_SemPadrao_PentesPrimeiroEVaziosDepois()
    {
        var s = HomeSummary.Slots([Stick("DIMM 1")], 2);
        Assert.Equal(["DIMM 1", "Slot 2"], s.Select(x => x.Label));
        Assert.Single(HomeSummary.Slots([Stick("X")], null));
        Assert.Empty(HomeSummary.Slots([], null));
    }

    [Fact]
    public void Slots_SimuladorComMenosSlots_CortaOsPentes()
    {
        Assert.Equal(2, HomeSummary.Slots([Stick("DIMM_B1"), Stick("DIMM_C1"), Stick("DIMM_D1")], 2).Count);
        Assert.Equal(8, HomeSummary.Slots([Stick("DIMM_B1"), Stick("DIMM_C1")], 8).Count);
    }

    [Fact]
    public void Fill_SemVelocidade_Nulo()
    {
        Assert.Null(HomeSummary.Fill(new MemoryModule("A1", 1, null, null, 2400, null, null, null)));
        Assert.Null(HomeSummary.Fill(new MemoryModule("A1", 1, null, 3200, null, null, null, null)));
        Assert.Equal(1, HomeSummary.Fill(Stick("A1", 2400, 3200))); // nunca passa de cheio
    }

    [Fact]
    public void ChannelHint_X99TresPentes_DizQuadChannelNoA1()
    {
        var s = HomeSummary.Slots([Stick("DIMM_B1"), Stick("DIMM_C1"), Stick("DIMM_D1")], 4);
        var h = HomeSummary.ChannelHint(s, laptop: false);
        Assert.Equal(HintLevel.Warn, h!.Level);
        Assert.Equal("3 pentes em 3 canais (tri channel). Com um 4º pente igual no A1, vira quad channel e a memória fica mais rápida.", h.Text);
    }

    [Fact]
    public void ChannelHint_DoisIguaisNoNotebook_Completo()
    {
        var s = HomeSummary.Slots([Stick("DIMM 1"), Stick("DIMM 2")], 2);
        var h = HomeSummary.ChannelHint(s, laptop: true);
        Assert.Equal(new Hint(HintLevel.Ok, "2 pentes iguais: dual channel completo."), h);
    }

    [Fact]
    public void ChannelHint_UmPenteNaPlacaComum_SugereOOutroCanal()
    {
        var s = HomeSummary.Slots([Stick("DIMM_A2")], 4);
        var h = HomeSummary.ChannelHint(s, laptop: false);
        Assert.Equal(HintLevel.Warn, h!.Level);
        Assert.Contains("no B2, vira dual channel", h.Text);
    }

    [Fact]
    public void ChannelHint_SemPente_Nulo() =>
        Assert.Null(HomeSummary.ChannelHint(HomeSummary.Slots([], 4), false));

    [Fact]
    public void ConnectedNow_ComNulos_SemLeitura()
    {
        var rows = HomeSummary.ConnectedNow(null);
        Assert.All(rows, r => Assert.Equal("sem leitura", r.Value));
        Assert.All(rows, r => Assert.Equal(0, r.Lit));

        var semUsb = HomeSummary.ConnectedNow(new MachineLayout { Usb3InUse = 2, Network = new NetLink("Realtek", true, null) });
        Assert.Equal("sem leitura", semUsb[0].Value);
        Assert.Equal("Rede por cabo", semUsb[2].Name);
        Assert.Equal("sem leitura", semUsb[2].Value);
    }

    [Fact]
    public void ConnectedNow_ContaUsbERede()
    {
        var rows = HomeSummary.ConnectedNow(new MachineLayout
        {
            UsbSpeedKnown = true, Usb3InUse = 2, Usb2InUse = 3, Network = new NetLink("Intel AX200", false, 866_700_000),
        });
        Assert.Equal(("2 em uso", 2), (rows[0].Value, rows[0].Lit));
        Assert.Equal(("3 em uso", 3), (rows[1].Value, rows[1].Lit));
        Assert.Equal(("Wi-Fi", "867 Mbps"), (rows[2].Name, rows[2].Value));
        var lento = HomeSummary.ConnectedNow(new MachineLayout { UsbSpeedKnown = true, Usb2InUse = 6, Usb2CapableOf3 = 1 });
        Assert.Equal(("6 em uso (1 aguenta 3.0)", 6), (lento[1].Value, lento[1].Lit));
        Assert.Equal("1 Gbps", HomeSummary.LinkSpeed(1_000_000_000));
        Assert.Equal("2,5 Gbps", HomeSummary.LinkSpeed(2_500_000_000));
    }

    [Fact]
    public void Textos_DoSistema()
    {
        Assert.Equal("Equilibrado", HomeSummary.PowerPlan(new Guid("381b4222-f694-41f0-9685-ff5bb260df2e")));
        Assert.Equal("Personalizado", HomeSummary.PowerPlan(Guid.NewGuid()));
        Assert.Equal("sem leitura", HomeSummary.PowerPlan(null));
        Assert.Equal("3 h 14 min", HomeSummary.Uptime(new TimeSpan(3, 14, 59)));
        Assert.Equal("12 min", HomeSummary.Uptime(TimeSpan.FromMinutes(12)));
        Assert.Equal("1 dia e 2 h", HomeSummary.Uptime(new TimeSpan(1, 2, 0, 0)));
        var now = new DateTime(2026, 11, 22, 12, 23, 0);
        Assert.Equal("hoje, 09:09", HomeSummary.BootText(new DateTime(2026, 11, 22, 9, 9, 0), now));
        Assert.Equal("ontem, 22:40", HomeSummary.BootText(new DateTime(2026, 11, 21, 22, 40, 0), now));
        Assert.Equal("15/09/2026 (há 2 meses)", HomeSummary.InstalledText(new DateTime(2026, 9, 15), now));
        Assert.Equal("03/02/2025 (há 1 ano)", HomeSummary.InstalledText(new DateTime(2025, 2, 3), now));
        Assert.Equal("UEFI, Secure Boot ligado", HomeSummary.Firmware(true, true));
        Assert.Equal("UEFI", HomeSummary.Firmware(true, null));
        Assert.Equal("sem leitura", HomeSummary.Firmware(null, null));
    }

    [Fact]
    public void BatteryLines_CargaESaude()
    {
        var lines = HomeSummary.BatteryLines(
        [
            new("Carga atual", "78%"), new("Estado", "Carregando"), new("Desgaste", "14,0%"), new("Ciclos de carga", "212"),
        ]);
        Assert.Equal([("Bateria", "78%, carregando"), ("Saúde da bateria", "86% da original, 212 ciclos")], lines);
        Assert.Empty(HomeSummary.BatteryLines([]));
    }

    [Fact]
    public void Monitors_JuntaLigacaoEResolucao()
    {
        var rows = HomeSummary.Monitors(
            [new MonitorInfo("AOC", "24G2", null, 1920, 1080, 60, 75, null)],
            [new MonitorLink("AOC 24G2", "DisplayPort", 60, 75, false), new MonitorLink("ITE9320", "HDMI", 60, null, false)]);
        Assert.Equal(2, rows.Count);
        Assert.Equal(new HomeSummary.MonitorRow("AOC 24G2", "DisplayPort", "1920 x 1080", 60, 75, false), rows[0]);
        Assert.Equal(("ITE9320", "sem leitura", null), (rows[1].Name, rows[1].Resolution, rows[1].MaxHz));
        Assert.Equal(HintLevel.Warn, HomeSummary.RefreshHint(rows[0])!.Level);
        Assert.Null(HomeSummary.RefreshHint(rows[1]));

        var semLayout = HomeSummary.Monitors([new MonitorInfo("AOC", "24G2", null, 1920, 1080, 75, 75, null)], null);
        Assert.Null(semLayout[0].Connection);
        Assert.Equal(HintLevel.Ok, HomeSummary.RefreshHint(semLayout[0])!.Level);
    }

    [Fact]
    public void Monitors_JuntaPeloNomeMesmoComOrdemDiferente()
    {
        var rows = HomeSummary.Monitors(
            [new MonitorInfo("AOC", "24G2", null, 1920, 1080, 144, 144, null), new MonitorInfo("LG", "27GL", null, 2560, 1440, 60, 60, null)],
            [new MonitorLink("LG 27GL", "HDMI", 60, 75, false), new MonitorLink("AOC 24G2", "DisplayPort", 144, 144, false)]);
        Assert.Equal(("AOC 24G2", "DisplayPort", 144), (rows[0].Name, rows[0].Connection, rows[0].NowHz));
        Assert.Equal(("LG 27GL", "HDMI", 60), (rows[1].Name, rows[1].Connection, rows[1].NowHz));
    }

    [Fact]
    public void DriverText_NvidiaVersaoDoPainel()
    {
        Assert.Equal("581.57, de 22/07/2026", HomeSummary.DriverText("NVIDIA GeForce RTX 5060", "32.0.15.8157", new DateOnly(2026, 7, 22)));
        Assert.Equal("31.0.101.5186", HomeSummary.DriverText("Intel(R) UHD Graphics", "31.0.101.5186", null));
        Assert.Equal("sem leitura", HomeSummary.DriverText("NVIDIA", null, null));
    }

    [Theory]
    [InlineData("Intel(R) Xeon(R) CPU E5-2667 v4 @ 3.20GHz", "Xeon E5-2667 v4")]
    [InlineData("AMD Ryzen 5 5600H with Radeon Graphics", "Ryzen 5 5600H")]
    [InlineData("12th Gen Intel(R) Core(TM) i5-1235U", "Core i5-1235U")]
    [InlineData(null, "Processador")]
    public void CpuTitle_NomeCurto(string? name, string title) => Assert.Equal(title, HomeSummary.CpuTitle(name));

    [Fact]
    public void ChannelHint_TresPentesA1A2B1_Desbalanceado()
    {
        var s = HomeSummary.Slots([Stick("DIMM_A1"), Stick("DIMM_A2"), Stick("DIMM_B1")], 4);
        var h = HomeSummary.ChannelHint(s, laptop: false);
        Assert.Equal(HintLevel.Warn, h!.Level);
        Assert.Contains("desbalanceado", h.Text);
        Assert.DoesNotContain("completo", h.Text);
    }

    [Theory]
    [InlineData("DIMM_A1")]
    [InlineData("DIMM_A1", "DIMM_A2")]
    public void ChannelHint_SemNumeroDeSlots_UmCanalSo_NaoDizCompleto(params string[] sticks)
    {
        var h = HomeSummary.ChannelHint(HomeSummary.Slots([.. sticks.Select(x => Stick(x))], null), laptop: false);
        Assert.Equal(HintLevel.Warn, h!.Level);
        Assert.Contains("single channel", h.Text);
        Assert.DoesNotContain("completo", h.Text);
    }

    [Fact]
    public void ChannelHint_DoisNoMesmoCanal_SugereMudarUmDeLugar()
    {
        var s = HomeSummary.Slots([Stick("DIMM_A1"), Stick("DIMM_A2")], 4);
        var h = HomeSummary.ChannelHint(s, laptop: false);
        Assert.Equal(HintLevel.Warn, h!.Level);
        Assert.Contains("Mudando o pente", h.Text);
        Assert.DoesNotContain("º pente", h.Text);
    }

    [Fact]
    public void RefreshHint_59Hz_Aceita60_NaoAvisa()
    {
        var h = HomeSummary.RefreshHint(new HomeSummary.MonitorRow("M", null, "1 x 1", 59, 60, false));
        Assert.Equal(HintLevel.Ok, h!.Level);
    }
}
