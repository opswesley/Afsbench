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

    private static IEnumerable<L> PcDoLucas()
    {
        yield return new("CPU", "/cpu", Cpu, "Pacote", SensorKind.Temperature, "°C", 46, 35, 84);
        for (var i = 1; i <= 8; i++)
            yield return new("CPU", "/cpu", Cpu, $"Núcleo {i}", SensorKind.Temperature, "°C", 38 + i % 5, 33, 82 - i);
        yield return new("CPU", "/cpu", Cpu, "Clock médio", SensorKind.Clock, "MHz", 3410, 1200, 3600);
        yield return new("CPU", "/cpu", Cpu, "Núcleo mais rápido", SensorKind.Clock, "MHz", 3600, 1200, 3600);
        yield return new("CPU", "/cpu", Cpu, "Uso total", SensorKind.Load, "%", 7, 0, 100);
        yield return new("CPU", "/cpu", Cpu, "Thread mais usada", SensorKind.Load, "%", 31, 0, 100);
        yield return new("CPU", "/cpu", Cpu, "Consumo do pacote", SensorKind.Power, "W", 38.4, 22.1, 121.6);
        yield return new("CPU", "/cpu", Cpu, "TDP", SensorKind.Power, "W", 135, 135, 135);
        yield return new("CPU", "/cpu", Cpu, "Tensão do núcleo", SensorKind.Voltage, "V", 1.021, 0.781, 1.183);

        yield return new("GPU", "/gpu", Gpu, "Chip", SensorKind.Temperature, "°C", 44, 39, 72);
        yield return new("GPU", "/gpu", Gpu, "Ponto mais quente", SensorKind.Temperature, "°C", 52, 46, 84);
        yield return new("GPU", "/gpu", Gpu, "Memória", SensorKind.Temperature, "°C", 50, 44, 78);
        yield return new("GPU", "/gpu", Gpu, "Clock do chip", SensorKind.Clock, "MHz", 1830, 210, 3090);
        yield return new("GPU", "/gpu", Gpu, "Clock da memória", SensorKind.Clock, "MHz", 14001, 405, 14001);
        yield return new("GPU", "/gpu", Gpu, "Uso", SensorKind.Load, "%", 6, 0, 99);
        yield return new("GPU", "/gpu", Gpu, "Memória de vídeo usada", SensorKind.SmallData, "MB", 1946, 1229, 6553);
        yield return new("GPU", "/gpu", Gpu, "Consumo", SensorKind.Power, "W", 18.2, 9.1, 145.3);
        yield return new("GPU", "/gpu", Gpu, "Ventoinha", SensorKind.Fan, "RPM", 0, 0, 2140);
        yield return new("GPU", "/gpu", Gpu, "Ventoinha (força)", SensorKind.Other, "%", 0, 0, 62);

        yield return new("Disco", "/ssd/0", "GIGABYTE GP-GSTFS31480GNTD", "Temperatura", SensorKind.Temperature, "°C", 38, 34, 46);
        yield return new("Disco", "/ssd/0", "GIGABYTE GP-GSTFS31480GNTD", "Atividade", SensorKind.Load, "%", 3, 0, 100);
        yield return new("Disco", "/ssd/0", "GIGABYTE GP-GSTFS31480GNTD", "Espaço usado", SensorKind.Load, "%", 56, 56, 57);
        yield return new("Disco", "/hdd/1", "ST2000DM008-2UB102", "Temperatura", SensorKind.Temperature, "°C", 34, 31, 39);
        yield return new("Disco", "/hdd/1", "ST2000DM008-2UB102", "Atividade", SensorKind.Load, "%", 0, 0, 71);
        yield return new("Disco", "/hdd/1", "ST2000DM008-2UB102", "Espaço usado", SensorKind.Load, "%", 67, 67, 67);
        yield return new("Disco", "/hdd/2", "WDC WD5000LPVX USB Device", "Temperatura", SensorKind.Temperature, "°C", null, null, null);
        yield return new("Disco", "/hdd/2", "WDC WD5000LPVX USB Device", "Atividade", SensorKind.Load, "%", 0, 0, 12);
        yield return new("Disco", "/hdd/2", "WDC WD5000LPVX USB Device", "Espaço usado", SensorKind.Load, "%", 93, 93, 93);

        yield return new("Placa-mãe", "/mb", Mb, "Sistema", SensorKind.Temperature, "°C", 41, 38, 49);
        yield return new("Placa-mãe", "/mb", Mb, "Chipset", SensorKind.Temperature, "°C", null, null, null);
        yield return new("Placa-mãe", "/mb", Mb, "Ventoinha do processador", SensorKind.Fan, "RPM", 1120, 980, 1890);
        yield return new("Placa-mãe", "/mb", Mb, "Ventoinha 2", SensorKind.Fan, "RPM", null, null, null);
        yield return new("Placa-mãe", "/mb", Mb, "Ventoinha 3", SensorKind.Fan, "RPM", 860, 840, 1210);
        yield return new("Placa-mãe", "/mb", Mb, "+12 V", SensorKind.Voltage, "V", 12.096, 12.0, 12.192);
        yield return new("Placa-mãe", "/mb", Mb, "+5 V", SensorKind.Voltage, "V", 5.04, 5.0, 5.06);
        yield return new("Placa-mãe", "/mb", Mb, "+3,3 V", SensorKind.Voltage, "V", 3.312, 3.296, 3.328);

        yield return new("Memória", "/ram", "24 GB DDR4", "Em uso", SensorKind.Data, "GB", 9.8, 7.1, 14.2);
        yield return new("Memória", "/ram", "24 GB DDR4", "Livre", SensorKind.Data, "GB", 14.2, 9.8, 16.9);
        yield return new("Memória", "/ram", "24 GB DDR4", "Uso", SensorKind.Load, "%", 41, 30, 59);

        yield return new("Rede", "/nic", "Realtek PCIe GbE", "Baixando", SensorKind.Throughput, "B/s", 150_000, 0, 51_500_000);
        yield return new("Rede", "/nic", "Realtek PCIe GbE", "Enviando", SensorKind.Throughput, "B/s", 37_000, 0, 4_750_000);
        yield return new("Rede", "/nic", "Realtek PCIe GbE", "Recebido desde que ligou", SensorKind.Data, "GB", 3.4, 3.1, 3.4);
        yield return new("Rede", "/nic", "Realtek PCIe GbE", "Uso da placa", SensorKind.Load, "%", 0, 0, 41);
    }

    private static SensorSnapshot Snap(Func<L, double?> value) => new(DateTimeOffset.Now,
        PcDoLucas().Select(l => new SensorReading(l.Dev + "/" + l.Name, l.Dev, l.DevName, l.Type, l.Kind, l.Name, value(l), l.Unit)).ToList());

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
        Assert.Equal(["Temperaturas", "Clocks", "Uso", "Energia", "Tensões"], vm.Cpu.Sections.Select(s => s.Title));
        Assert.Equal(["Temperaturas", "Clocks", "Uso", "Energia", "Ventoinhas"], vm.Gpu.Sections.Select(s => s.Title));
        Assert.Equal("3 discos", vm.Disks.Model);
        var pacote = vm.Cpu.Sections[0].Rows[0];
        Assert.Equal(("46", "°C", "35", "84"), (pacote.ValueNumber, pacote.UnitText, pacote.MinText, pacote.MaxText));
        var baixando = vm.Net.Sections.Single().Rows[0];
        Assert.Equal("49,1 MB/s", baixando.MaxText);
        Assert.Equal("146,5", baixando.ValueNumber);
        Assert.Equal("KB/s", baixando.UnitText);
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
