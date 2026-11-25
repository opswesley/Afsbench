using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Sensors;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace AfsBench.App.Tests;

/// <summary>Hardware > Sensores: a tela inteira com as leituras do PC do Lucas, nas duas larguras.</summary>
[Collection("Headless")]
public sealed class SensorsViewTests
{
    // [tipo, dispositivo, nome do dispositivo, leitura, tipo da leitura, unidade, agora, mín., máx.]
    private sealed record L(string Type, string Dev, string DevName, string Name, SensorKind Kind, string Unit, double? Now, double? Min, double? Max);

    private const string Cpu = "Intel Xeon E5-2667 v4", Gpu = "NVIDIA GeForce RTX 5060", Mb = "X99-H9S";

    // Os nomes que o LibreHardwareMonitor 0.9.6 entrega de verdade; a tela traduz (SensorNames.Pt).
    private static IEnumerable<L> PcDoLucas()
    {
        const string C = "/intelcpu/0", G = "/gpu-nvidia/0", M = "/lpc/nct6791d";
        for (var i = 1; i <= 8; i++)
            yield return new("CPU", C, Cpu, $"CPU Core #{i}", SensorKind.Temperature, "°C", 38 + i % 5, 33, 82 - i);
        yield return new("CPU", C, Cpu, "CPU Package", SensorKind.Temperature, "°C", 46, 35, 84);
        yield return new("CPU", C, Cpu, "Core Max", SensorKind.Temperature, "°C", 42, 35, 82);
        yield return new("CPU", C, Cpu, "Core Average", SensorKind.Temperature, "°C", 40, 33, 77);
        for (var i = 1; i <= 8; i++)
            yield return new("CPU", C, Cpu, $"CPU Core #{i} Distance to TjMax", SensorKind.Temperature, "°C", 49 - i % 5, 9 + i, 54);
        yield return new("CPU", C, Cpu, "Bus Speed", SensorKind.Clock, "MHz", 100, 100, 100);
        for (var i = 1; i <= 8; i++)
            yield return new("CPU", C, Cpu, $"CPU Core #{i}", SensorKind.Clock, "MHz", 3400 + (i % 3) * 100, 1200, 3600);
        yield return new("CPU", C, Cpu, "CPU Total", SensorKind.Load, "%", 7, 0, 100);
        yield return new("CPU", C, Cpu, "CPU Core Max", SensorKind.Load, "%", 31, 0, 100);
        for (var i = 1; i <= 8; i++)
            for (var t = 1; t <= 2; t++)
                yield return new("CPU", C, Cpu, $"CPU Core #{i} Thread #{t}", SensorKind.Load, "%", (i * 7 + t * 3) % 32, 0, 100);
        yield return new("CPU", C, Cpu, "CPU Package", SensorKind.Power, "W", 38.4, 22.1, 121.6);
        yield return new("CPU", C, Cpu, "CPU Cores", SensorKind.Power, "W", 24.9, 12.3, 104.8);
        yield return new("CPU", C, Cpu, "CPU Memory", SensorKind.Power, "W", 6.2, 5.8, 9.4);
        yield return new("CPU", C, Cpu, "CPU TDP", SensorKind.Power, "W", 135, 135, 135);

        yield return new("GPU", G, Gpu, "GPU Core", SensorKind.Temperature, "°C", 44, 39, 72);
        yield return new("GPU", G, Gpu, "GPU Hot Spot", SensorKind.Temperature, "°C", 52, 46, 84);
        yield return new("GPU", G, Gpu, "GPU Memory Junction", SensorKind.Temperature, "°C", 50, 44, 78);
        yield return new("GPU", G, Gpu, "GPU Core", SensorKind.Clock, "MHz", 1830, 210, 3090);
        yield return new("GPU", G, Gpu, "GPU Memory", SensorKind.Clock, "MHz", 14001, 405, 14001);
        yield return new("GPU", G, Gpu, "GPU Video", SensorKind.Clock, "MHz", 1365, 765, 2580);
        yield return new("GPU", G, Gpu, "GPU Core", SensorKind.Load, "%", 6, 0, 99);
        yield return new("GPU", G, Gpu, "GPU Memory Controller", SensorKind.Load, "%", 4, 0, 71);
        yield return new("GPU", G, Gpu, "GPU Video Engine", SensorKind.Load, "%", 0, 0, 18);
        yield return new("GPU", G, Gpu, "GPU Bus", SensorKind.Load, "%", 1, 0, 23);
        yield return new("GPU", G, Gpu, "GPU Memory", SensorKind.Load, "%", 24, 15, 80);
        yield return new("GPU", G, Gpu, "GPU Memory Used", SensorKind.SmallData, "MB", 1946, 1229, 6553);
        yield return new("GPU", G, Gpu, "GPU Memory Free", SensorKind.SmallData, "MB", 6206, 1599, 6923);
        yield return new("GPU", G, Gpu, "GPU PCIe Rx", SensorKind.Throughput, "B/s", 12_400_000, 0, 1_540_000_000);
        yield return new("GPU", G, Gpu, "GPU PCIe Tx", SensorKind.Throughput, "B/s", 3_100_000, 0, 412_000_000);
        yield return new("GPU", G, Gpu, "GPU Package", SensorKind.Power, "W", 18.2, 9.1, 145.3);
        yield return new("GPU", G, Gpu, "GPU Fan", SensorKind.Fan, "RPM", 0, 0, 2140);
        yield return new("GPU", G, Gpu, "GPU Fan", SensorKind.Other, "%", 0, 0, 62);

        const string Ssd = "GIGABYTE GP-GSTFS31480GNTD", Hd = "ST2000DM008-2UB102", Usb = "WDC WD5000LPVX USB Device";
        yield return new("Disco", "/ssd/0", Ssd, "Temperature", SensorKind.Temperature, "°C", 38, 34, 46);
        yield return new("Disco", "/ssd/0", Ssd, "Used Space", SensorKind.Load, "%", 56, 56, 57);
        yield return new("Disco", "/ssd/0", Ssd, "Total Activity", SensorKind.Load, "%", 3, 0, 100);
        yield return new("Disco", "/ssd/0", Ssd, "Read Rate", SensorKind.Throughput, "B/s", 1_200_000, 0, 512_000_000);
        yield return new("Disco", "/ssd/0", Ssd, "Write Rate", SensorKind.Throughput, "B/s", 340_000, 0, 410_000_000);
        yield return new("Disco", "/ssd/0", Ssd, "Data Written", SensorKind.Data, "GB", 18_432, 18_431, 18_432);
        yield return new("Disco", "/hdd/1", Hd, "Temperature", SensorKind.Temperature, "°C", 34, 31, 39);
        yield return new("Disco", "/hdd/1", Hd, "Used Space", SensorKind.Load, "%", 67, 67, 67);
        yield return new("Disco", "/hdd/1", Hd, "Total Activity", SensorKind.Load, "%", 0, 0, 71);
        yield return new("Disco", "/hdd/2", Usb, "Temperature", SensorKind.Temperature, "°C", null, null, null);
        yield return new("Disco", "/hdd/2", Usb, "Used Space", SensorKind.Load, "%", 93, 93, 93);
        yield return new("Disco", "/hdd/2", Usb, "Total Activity", SensorKind.Load, "%", 0, 0, 12);

        yield return new("Placa-mãe", M, Mb, "CPU", SensorKind.Temperature, "°C", 41, 38, 49);
        yield return new("Placa-mãe", M, Mb, "System", SensorKind.Temperature, "°C", 36, 33, 40);
        yield return new("Placa-mãe", M, Mb, "Temperature #3", SensorKind.Temperature, "°C", null, null, null);
        yield return new("Placa-mãe", M, Mb, "Fan #1", SensorKind.Fan, "RPM", 1120, 980, 1890);
        yield return new("Placa-mãe", M, Mb, "Fan #2", SensorKind.Fan, "RPM", null, null, null);
        yield return new("Placa-mãe", M, Mb, "Fan #3", SensorKind.Fan, "RPM", 860, 840, 1210);
        yield return new("Placa-mãe", M, Mb, "Vcore", SensorKind.Voltage, "V", 1.021, 0.781, 1.183);
        yield return new("Placa-mãe", M, Mb, "+3.3V", SensorKind.Voltage, "V", 3.312, 3.296, 3.328);
        yield return new("Placa-mãe", M, Mb, "+12V", SensorKind.Voltage, "V", 12.096, 12.0, 12.192);

        yield return new("Memória", "/ram", "Total Memory", "Memory Used", SensorKind.Data, "GB", 9.8, 7.1, 14.2);
        yield return new("Memória", "/ram", "Total Memory", "Memory Available", SensorKind.Data, "GB", 14.2, 9.8, 16.9);
        yield return new("Memória", "/ram", "Total Memory", "Memory", SensorKind.Load, "%", 41, 30, 59);
        yield return new("Memória", "/vram", "Virtual Memory", "Virtual Memory Used", SensorKind.Data, "GB", 13.1, 10.4, 19.8);
        yield return new("Memória", "/vram", "Virtual Memory", "Virtual Memory Available", SensorKind.Data, "GB", 14.9, 8.2, 17.6);
        yield return new("Memória", "/vram", "Virtual Memory", "Virtual Memory", SensorKind.Load, "%", 47, 37, 71);

        // A Realtek já com o nome curto: o provedor troca o nome do LHM pela descrição limpa (NetworkAdapters.CleanName).
        const string Nic = "Realtek PCIe GbE", N = "/nic/{6b1f6f2a-6a0e-4f43-9d0b-1a2b3c4d5e6f}";
        yield return new("Rede", N, Nic, "Upload Speed", SensorKind.Throughput, "B/s", 37_000, 0, 4_750_000);
        yield return new("Rede", N, Nic, "Download Speed", SensorKind.Throughput, "B/s", 150_000, 0, 51_500_000);
        yield return new("Rede", N, Nic, "Data Uploaded", SensorKind.Data, "GB", 0.4, 0.3, 0.4);
        yield return new("Rede", N, Nic, "Data Downloaded", SensorKind.Data, "GB", 3.4, 3.1, 3.4);
        yield return new("Rede", N, Nic, "Network Utilization", SensorKind.Load, "%", 0, 0, 41);
    }

    private static SensorSnapshot Snap(Func<L, double?> value) => new(DateTimeOffset.Now,
        PcDoLucas().Select((l, i) => new SensorReading($"{l.Dev}/{l.Kind}/{l.Name}/{i}", l.Dev, l.DevName, l.Type, l.Kind, l.Name, value(l), l.Unit)).ToList());

    /// <summary>Passa pelo mínimo e pelo máximo antes de chegar no valor de agora.</summary>
    internal static SensorsViewModel Vm()
    {
        var vm = new SensorsViewModel(a => a());
        vm.Apply(Snap(l => l.Min));
        vm.Apply(Snap(l => l.Max));
        vm.Apply(Snap(l => l.Now));
        return vm;
    }

    [Fact]
    public void Vm_PcDoLucas_CartoesNoLugarCerto()
    {
        var vm = Vm();
        Assert.Equal(["Temperaturas", "Clocks", "Uso", "Energia"], vm.Cpu.Sections.Select(s => s.Title));
        Assert.Equal(["Temperaturas", "Clocks", "Uso", "Energia", "Ventoinhas"], vm.Gpu.Sections.Select(s => s.Title));
        Assert.Equal("3 discos", vm.Disks.Model);
        Assert.Equal("Memória física e Memória virtual", vm.Ram.Model);
        Assert.Equal("Realtek PCIe GbE", vm.Net.Model);

        var temps = vm.Cpu.Sections[0].Rows;
        Assert.Equal(["Núcleo 1", "Núcleo 2"], temps.Take(2).Select(r => r.Label));
        var pacote = temps.Single(r => r.Label == "Pacote");
        Assert.Equal(("46", "°C", "35", "84"), (pacote.ValueNumber, pacote.UnitText, pacote.MinText, pacote.MaxText));
        Assert.Contains(temps, r => r.Label == "Núcleo 3: margem até o limite");
        Assert.Contains(vm.Cpu.Sections[2].Rows, r => r.Label == "Núcleo 8, thread 2");

        var gpuUso = vm.Gpu.Sections.Single(x => x.Title == "Uso").Rows;
        Assert.Equal("1,4 GB/s", gpuUso.Single(r => r.Label == "PCIe recebendo").MaxText);
        Assert.Equal(["Ventoinha", "Ventoinha (força)"], vm.Gpu.Sections.Single(x => x.Title == "Ventoinhas").Rows.Select(r => r.Label));

        var rede = vm.Net.Sections.Single().Rows;
        Assert.Equal(["Enviando", "Baixando", "Enviado desde que ligou", "Recebido desde que ligou", "Uso da placa"], rede.Select(r => r.Label));
        Assert.Equal(("146,5", "KB/s", "0,0 MB/s", "49,1 MB/s"), (rede[1].ValueNumber, rede[1].UnitText, rede[1].MinText, rede[1].MaxText));
        Assert.Equal(("-", "-"), (rede[3].MinText, rede[3].MaxText));
    }

    private static void Tela(string nome, int w, int h)
    {
        var vm = Vm();
        var janela = new Window { Width = w, Height = h };
        janela.Bind(Window.BackgroundProperty, janela.GetResourceObservable("Afs.Bg"));
        janela.Styles.Add(new FluentTheme());
        janela.Styles.Add(new StyleInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Rework.axaml") });
        janela.Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://AfsBench/")) { Source = new Uri("avares://AfsBench/Theme/Icons.axaml") });
        janela.Resources["Afs.Font"] = new FontFamily("avares://AfsBench/Assets/Fonts#Onest");
        janela.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        var view = new SensorsView { DataContext = vm };
        // As margens da página no programa (28 à esquerda, 22 à direita).
        janela.Content = new Border { Padding = new Thickness(28, 0, 22, 0), Child = view };
        janela.Show();
        Dispatcher.UIThread.RunJobs();
        var (bmp, pintados) = MachineArtTests.Renderizar(janela, w, h);
        Assert.True(pintados > w * h / 2, $"{nome}: só {pintados} pixels pintados");

        // Os cartões enchem a altura: o último de cada coluna termina perto do pé da página.
        var cartoes = view.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("pc")).ToList();
        Assert.Equal(6, cartoes.Count);
        var root = view.FindControl<Grid>("Root")!;
        Assert.True(root.Bounds.Height >= h - 8 - 1, $"{nome}: a página tem {root.Bounds.Height} de {h}");

        MachineArtTests.Salvar(bmp, nome);
        bmp.Dispose();
        janela.Close();
    }

    [Fact]
    public Task Sensores_RenderizaNasDuasLarguras() => TileTests.Sessao.Dispatch(() => MachineArtTests.ComTemaDeVerdade(() =>
    {
        Tela("sensores-1920", 1920, 1040);
        Tela("sensores-1366", 1366, 768);
    }), TestContext.Current.CancellationToken);
}
