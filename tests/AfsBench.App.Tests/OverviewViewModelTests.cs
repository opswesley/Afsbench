using AfsBench.App.ViewModels;
using AfsBench.Core.Hardware;
using AfsBench.Core.Sensors;
using Microsoft.Extensions.Time.Testing;

namespace AfsBench.App.Tests;

/// <summary>Dados de exemplo do Início: o PC do Lucas (Xeon, 3 pentes em 4 slots, RTX 5060 no x8, monitor por DisplayPort).</summary>
internal static class HomeSamples
{
    public static readonly DateTimeOffset Now = new(2026, 11, 22, 15, 23, 0, TimeSpan.Zero);

    public static HardwareInventory Desktop() => new(Now,
        new OsInfo("Microsoft Windows 11 Pro", "10.0.26200", "26200", "64 bits"),
        new MotherboardInfo("INTEL", "X99-H9S", "American Megatrends Inc.", "5.11", new DateOnly(2024, 11, 26)),
        [new CpuInfo("AMD Ryzen 7 5700X 8-Core Processor", "AuthenticAMD", 8, 16, 3201, null, 2048, 25600, "SOCKET 0", [])],
        [
            new MemoryModule("DIMM_B1", 8L << 30, "DDR4", 3200, 2400, null, "TEAMGROUP-UD4-3200", null),
            new MemoryModule("DIMM_C1", 8L << 30, "DDR4", 2667, 2400, null, "RM-D4-2667", null),
            new MemoryModule("DIMM_D1", 8L << 30, "DDR4", 2667, 2400, null, "RM-D4-2667", null),
        ],
        [new DiskInfo("GIGABYTE GP-GSTFS31480GNTD", null, 480_103_981_056, "SSD", "SATA", "Saudável", null, null, null)],
        [new GpuInfo("NVIDIA GeForce RTX 5060", "PCI-VEN_10DE-DEV_2D05", 8L << 30, "32.0.15.8157", new DateOnly(2026, 7, 22))],
        [
            new MonitorInfo("AOC", "24G2", null, 1920, 1080, 60, 75, "NVIDIA GeForce RTX 5060"),
            new MonitorInfo(null, null, null, 1920, 1080, 60, 60, "NVIDIA GeForce RTX 5060"),
        ]);

    /// <summary>Para as imagens do README (AFSBENCH_README=1): o Início com os aparelhos USB de um PC de verdade (3 de fora e 3 internos).</summary>
    public static MachineLayout Layout()
    {
        var baseLayout = BaseLayout();
        if (Environment.GetEnvironmentVariable("AFSBENCH_README") != "1")
            return baseLayout;
        return baseLayout with
        {
            Usb3InUse = 0, Usb2InUse = 3, Usb2CapableOf3 = 1,
            UsbDevices =
            [
                new("7825:a2a4", "Best USB Device", UsbKind.Other, false, 2, false, true),
                new("3151:502d", "Akko Keyboard", UsbKind.Input, false, 2, false, false),
                new("1d57:fa60", "2.4G Wireless Device", UsbKind.Input, false, 1, false, false),
                new("1462:7c95", "MYSTIC LIGHT", UsbKind.Lighting, false, 1, false, false),
                new("0489:e156", "Wireless_Device", UsbKind.Bluetooth, false, 2, false, false),
                new("12b7:1001", "USB Display", UsbKind.Cooler, false, 1, false, false),
            ],
        };
    }

    private static MachineLayout BaseLayout() => new()
    {
        MemorySlots = 4, Gpu = new PcieLink("NVIDIA GeForce RTX 5060", 8, 16), SataUsed = 2, UsbSpeedKnown = true, Usb3InUse = 2,
        Usb2InUse = 3, Network = new NetLink("Realtek PCIe GbE", true, 1_000_000_000),
        Monitors = [new("AOC 24G2", "DisplayPort", 60, 75, false), new("ITE9320", "HDMI", 60, 60, false)],
        InstalledAt = new DateTime(2026, 9, 15, 10, 0, 0, DateTimeKind.Utc), BootAt = Now.UtcDateTime.AddHours(-3).AddMinutes(-14),
        Uefi = true, SecureBoot = true, Tpm = "2.0",
    };

    public static IReadOnlyList<DriveCard> Drives() =>
    [
        new("C:", "Sistema", "SSD", "NTFS", "SSD Gigabyte", 446L << 30, 194L << 30, false),
        new("D:", "HD externo", "HD", "NTFS", "HD externo", 466L << 30, 185L << 30, true),
        new("Z:", "Jogos", "HD", "NTFS", "HD Seagate", 1800L << 30, 700L << 30, false),
    ];

    public static SensorSnapshot Snapshot()
    {
        SensorReading R(string type, SensorKind kind, string name, double? v, string comp = "/x") => new(name, comp, comp, type, kind, name, v, "");
        return new(Now,
        [
            R("CPU", SensorKind.Temperature, "Core Max", 49), R("CPU", SensorKind.Load, "CPU Total", 24), R("CPU", SensorKind.Load, "CPU Core #1", 61),
            R("CPU", SensorKind.Clock, "CPU Core #1", 3500), R("CPU", SensorKind.Power, "CPU Package", 38),
            R("GPU", SensorKind.Temperature, "GPU Core", 51), R("GPU", SensorKind.Load, "GPU Core", 6), R("GPU", SensorKind.Clock, "GPU Core", 2610),
            R("GPU", SensorKind.Power, "GPU Package", 21), R("GPU", SensorKind.SmallData, "GPU Memory Used", 1946),
            R("GPU", SensorKind.SmallData, "GPU Memory Total", 8151), R("GPU", SensorKind.Fan, "GPU Fan 1", 1150),
            R("GPU", SensorKind.Temperature, "GPU Memory Junction", 56), R("Memória", SensorKind.Data, "Memory Used", 11.4, "/ram"),
        ]);
    }

    public static OverviewViewModel Vm(HardwareInventory? inv = null, MachineLayout? layout = null, bool laptop = false)
    {
        var time = new FakeTimeProvider(Now);
        time.SetLocalTimeZone(TimeZoneInfo.Utc);
        var vm = new OverviewViewModel(() => inv ?? Desktop(), () => (87, 83), () => [], time)
        {
            Layout = () => layout,
            Drives = Drives,
            Chipset = () => "X99",
            HasBattery = () => laptop,
            PowerPlan = () => new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"),
            Hags = () => true,
            PawnIo = () => true,
            Processes = () => 212,
            HardwareErrors = _ => 0,
        };
        return vm;
    }
}

public class OverviewViewModelTests
{
    [Fact]
    public void OpenSocial_SoAsTresRedes()
    {
        var opened = new List<Uri>();
        var vm = HomeSamples.Vm();
        vm.OpenUrl = opened.Add;
        vm.OpenSocialCommand.Execute("Twitch");
        vm.OpenSocialCommand.Execute("YouTube");
        vm.OpenSocialCommand.Execute("TikTok");
        vm.OpenSocialCommand.Execute("https://exemplo.com");
        vm.OpenSocialCommand.Execute(null);
        Assert.Equal(["https://www.twitch.tv/afslucas", "https://www.youtube.com/c/@aflucas", "https://www.tiktok.com/@afslucas"],
            opened.Select(u => u.OriginalString));
    }

    [Fact]
    public async Task Refresh_PcDoLucas_PentesDicaPlacaEConectados()
    {
        var vm = HomeSamples.Vm(layout: HomeSamples.Layout());
        vm.Refresh();
        await vm.SlowRead;

        Assert.Equal(["A1", "B1", "C1", "D1"], vm.Sticks.Select(s => s.Label));
        Assert.False(vm.Sticks[0].Used);
        Assert.Equal(0.75, vm.Sticks[1].Fill); // 2400 de 3200
        Assert.True(vm.Sticks[1].Slow);
        Assert.Equal("Team Group", vm.Sticks[1].Brand);
        Assert.Equal("2400 de 3200", vm.Sticks[1].Speed);
        Assert.Equal("warn", vm.ChannelHint!.Level);
        Assert.False(vm.StatusOk && (vm.StatusWarn || vm.StatusBad)); // o ícone do selo segue a situação
        Assert.Contains("no A1, vira quad channel", vm.ChannelHint.Text);

        Assert.Equal("x8", vm.BoardSpec.GpuWidth);
        Assert.Equal("chipset AMD X99", vm.BoardTag);
        Assert.Contains(vm.BoardFacts, f => f == new FactRow("Placa de vídeo", "RTX 5060, PCIe x8 de x16"));
        Assert.Contains(vm.BoardFacts, f => f == new FactRow("Soquete", "AM4"));

        Assert.Equal(["2 em uso", "3 em uso", "1 Gbps"], vm.Connected.Select(c => c.Value));
        Assert.Equal([true, true, false, false], vm.Connected[0].Pips);
        Assert.True(vm.Connected[2].IsNet);

        Assert.Equal("DisplayPort", vm.MonitorRows[0].Connection);
        Assert.Equal(("60 Hz", "75 Hz"), (vm.MainNowHz, vm.MainMaxHz));
        Assert.Equal("warn", vm.RefreshHint!.Level);

        Assert.Equal("3 unidades, 2,6 TB", vm.DiskTag);
        Assert.Equal("1,6 TB usados, 1,1 TB livres", vm.DiskTotalText);
        Assert.Equal("ligado há 3 h 14 min", vm.UptimeTag);
        Assert.Contains(new FactRow("Windows", "Windows 11 Pro, build 26200"), vm.SystemFacts);
        Assert.Contains(new FactRow("Plano de energia", "Equilibrado"), vm.SystemFacts);
        Assert.Contains(new FactRow("Processos", "212 abertos"), vm.SystemFacts);
        Assert.Contains(new FactRow("Driver de vídeo", "581.57, de 22/07/2026"), vm.SystemFacts);
        Assert.Equal("ok", vm.ErrorsHint!.Level);
    }

    [Fact]
    public async Task Refresh_SemLayout_SemLeituraSemQuebrar()
    {
        var vm = HomeSamples.Vm(layout: null);
        vm.Refresh();
        await vm.SlowRead;
        Assert.Equal(3, vm.Sticks.Count); // sem o número de slots: só os pentes
        Assert.All(vm.Connected, c => Assert.Equal("sem leitura", c.Value));
        Assert.Null(vm.BoardSpec.GpuWidth);
        Assert.Null(vm.MonitorRows[0].Connection);
        Assert.Equal("", vm.UptimeTag);
        Assert.Null(vm.ErrorsHint); // sem a hora em que ligou, não conta erros
    }

    [Fact]
    public void Refresh_SemNada_NaoQuebra()
    {
        var vm = new OverviewViewModel(() => null, () => (87, 83), () => [], TimeProvider.System);
        vm.Refresh();
        vm.Add(new SensorSnapshot(DateTimeOffset.Now, []));
        Assert.Empty(vm.Sticks);
        Assert.False(vm.CpuTempMetric.HasValue);
        Assert.Equal("sem leitura", vm.CpuTempMetric.Shown);
        Assert.Equal("Processador", vm.CpuName);
    }

    [Fact]
    public void Graficos_PoucosPontos_MostramJuntandoLeituras()
    {
        var vm = HomeSamples.Vm();
        vm.Refresh();
        for (var i = 0; i < OverviewViewModel.MinSparkPoints - 1; i++)
            vm.Add(HomeSamples.Snapshot());
        Assert.True(vm.CpuSparkWaiting);
        Assert.True(vm.GpuSparkWaiting);
        vm.Add(HomeSamples.Snapshot());
        Assert.True(vm.CpuSparkReady);
        Assert.True(vm.GpuSparkReady);
        Assert.False(vm.CpuSparkWaiting);
    }

    [Fact]
    public void EtiquetaDeSaude_ClicarAbreAListaDeAvisos()
    {
        var vm = HomeSamples.Vm();
        vm.Refresh();
        Assert.False(vm.StatusOpen);
        Assert.NotEmpty(vm.StatusItems);
        vm.ToggleStatusCommand.Execute(null);
        Assert.True(vm.StatusOpen);
        vm.ToggleStatusCommand.Execute(null);
        Assert.False(vm.StatusOpen);
    }

    [Fact]
    public void Simulador_TrocaONumeroDeSlots()
    {
        var vm = HomeSamples.Vm(layout: HomeSamples.Layout());
        vm.Refresh();
        vm.SlotChoice = "8 slots";
        Assert.Equal(8, vm.Sticks.Count);
        Assert.Equal(8, vm.BoardSpec.Slots.Count);
        vm.SlotChoice = "2 slots";
        Assert.Equal(2, vm.Sticks.Count);
        vm.SlotChoice = "Seu PC";
        Assert.Equal(4, vm.Sticks.Count);
    }

    [Fact]
    public void Add_LeituraAoVivo()
    {
        var vm = HomeSamples.Vm(layout: HomeSamples.Layout());
        vm.Add(HomeSamples.Snapshot());
        Assert.Equal("49", vm.CpuTempMetric.Value);
        Assert.Equal("limite 87 °C", vm.CpuTempMetric.Sub);
        Assert.Equal("mais ocupado 61%", vm.CpuLoadMetric.Sub);
        Assert.Equal("3,5", vm.CpuClockMetric.Value);
        Assert.Equal("base 3,2 GHz", vm.CpuClockMetric.Sub);
        Assert.Equal("11,4", vm.MemUsed.Value);
        Assert.Equal("em uso de 24, 2400 MT/s", vm.MemUsed.Sub);
        Assert.Equal(["Uso", "Clock", "Consumo", "VRAM", "Ventoinha", "Memória"], vm.GpuMetrics.Select(m => m.Title));
        Assert.Equal("1,9", vm.GpuMetrics[3].Value);
        Assert.Equal("/ 8 GB", vm.GpuMetrics[3].Unit);
        Assert.Single(vm.CpuTempSpark);
    }

    [Fact]
    public void Notebook_IntegradaTemTresQuadrosEBateriaNoSistema()
    {
        var inv = HomeSamples.Desktop() with
        {
            Gpus = [new GpuInfo("Intel(R) Iris(R) Xe Graphics", null, null, "31.0.101.5186", null)],
            Memory = [new MemoryModule("DIMM 1", 8L << 30, "DDR4", 3200, 3200, null, null, null)],
        };
        var vm = HomeSamples.Vm(inv, HomeSamples.Layout() with { IsLaptop = true, MemorySlots = 2 }, laptop: true);
        vm.Battery = () => [new("Carga atual", "54%"), new("Estado", "Descarregando"), new("Desgaste", "9,0%"), new("Ciclos de carga", "140")];
        vm.Refresh();
        vm.Add(HomeSamples.Snapshot());
        Assert.True(vm.IsLaptop);
        Assert.True(vm.GpuIntegrated);
        Assert.Equal(["Uso", "Clock", "Da RAM em uso"], vm.GpuMetrics.Select(m => m.Title));
        Assert.Contains(new FactRow("Saúde da bateria", "91% da original, 140 ciclos"), vm.SystemFacts);
        Assert.Equal(54, vm.LaptopSpec.Battery);
        Assert.Null(vm.LaptopSpec.DedicatedLabel);
        Assert.Equal("2 slots SO-DIMM", vm.MemSlotsText);
    }
}
