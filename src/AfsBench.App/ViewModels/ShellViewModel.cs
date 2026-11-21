using AfsBench.Core.Drivers;
using AfsBench.Core.Formatting;
using AfsBench.Core.Sensors;
using AfsBench.Core.Testing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <param name="Icon">Glifo da fonte Segoe Fluent Icons / MDL2.</param>
/// <param name="Header">Título do grupo, mostrado acima do primeiro item de cada grupo.</param>
public sealed record NavItem(string Title, string Icon, ObservableObject Page, string? Header = null)
{
    public bool HasHeader => Header is not null;
}

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IDriverInstaller? pawnIo;

    public ShellViewModel(Func<bool> isElevated, HardwareViewModel hardware, SensorsViewModel sensors,
        IDriverInstaller? pawnIo = null, TestsViewModel? tests = null, MemoryViewModel? memory = null, GamesViewModel? games = null,
        BenchmarksViewModel? benchmarks = null, OptimizationViewModel? optimization = null, OverviewViewModel? overview = null,
        GpuViewModel? gpu = null, NetworkViewModel? network = null, BatteryViewModel? battery = null, AppsViewModel? apps = null,
        LibraryViewModel? library = null, CompareViewModel? compare = null, EstimateViewModel? estimate = null, DriversViewModel? drivers = null,
        OcGuideViewModel? ocGuide = null)
    {
        this.pawnIo = pawnIo;
        Hardware = hardware;
        Sensors = sensors;
        Tests = tests;
        var elevated = isElevated();
        ShowAdminWarning = !elevated;
        // Sem administrador o aviso de admin já explica a falta dos sensores; não empilha dois avisos.
        ShowPawnIoWarning = elevated && pawnIo is not null && !pawnIo.IsInstalled();
        // Sem a tela inicial (testes), "Visão geral" aponta para Hardware.
        var items = new List<NavItem>
        {
            new("Visão geral", "", (ObservableObject?)overview ?? hardware),
            new("Hardware", "", hardware, "HARDWARE"),
            // A aba da placa de vídeo entra logo depois de Hardware (abaixo).
            new("Sensores", "", sensors),
        };
        if (gpu is not null)
            items.Insert(2, new("Placa de vídeo", "", gpu));
        if (battery is not null)
            items.Insert(gpu is null ? 2 : 3, new("Bateria", "", battery));
        if (tests is not null)
            items.Add(new("Testes ao vivo", "", tests, "TESTES"));
        if (memory is not null)
            items.Add(new("Memória RAM", "", memory, tests is null ? "TESTES" : null));
        if (benchmarks is not null)
            items.Add(new("Benchmarks", "", benchmarks, tests is null && memory is null ? "TESTES" : null));
        if (compare is not null)
            items.Add(new("Resultados", "", compare, tests is null && memory is null && benchmarks is null ? "TESTES" : null));
        if (games is not null)
            items.Add(new("Jogos", "", games, "JOGOS"));
        if (library is not null)
            items.Add(new("Biblioteca", "", library, games is null ? "JOGOS" : null));
        if (estimate is not null)
            items.Add(new("FPS esperado", "\uE9D9", estimate, games is null && library is null ? "JOGOS" : null));
        if (optimization is not null)
            items.Add(new("Otimização", "", optimization, "FERRAMENTAS"));
        if (network is not null)
            items.Add(new("Rede", "", network, optimization is null ? "FERRAMENTAS" : null));
        if (apps is not null)
            items.Add(new("Programas", "", apps, optimization is null && network is null ? "FERRAMENTAS" : null));
        if (drivers is not null)
            items.Add(new("Drivers", "\uE772", drivers, optimization is null && network is null && apps is null ? "FERRAMENTAS" : null));
        if (ocGuide is not null)
            items.Add(new("Overclock na BIOS", "", ocGuide, optimization is null && network is null && apps is null && drivers is null ? "FERRAMENTAS" : null));
        NavItems = items;
        SelectedNav = NavItems[0];
    }

    public HardwareViewModel Hardware { get; }
    public SensorsViewModel Sensors { get; }
    public TestsViewModel? Tests { get; }
    public IReadOnlyList<NavItem> NavItems { get; }
    public bool ShowAdminWarning { get; }
    public string AdminWarningText => "Sem permissão de administrador: temperaturas de CPU e da placa-mãe não vão aparecer.";

    public bool ShowPawnIoWarning { get; }
    [ObservableProperty] public partial string PawnIoText { get; private set; } =
        "Driver PawnIO não instalado: sem temperatura do processador e sem sensores da placa-mãe.";
    [ObservableProperty] public partial bool IsInstallingPawnIo { get; private set; }

    [ObservableProperty] public partial NavItem SelectedNav { get; set; }
    [ObservableProperty] public partial ObservableObject? CurrentPage { get; private set; }

    // Resumo no rodapé do menu lateral.
    [ObservableProperty] public partial string SideCpuTemp { get; private set; } = "-";
    [ObservableProperty] public partial string SideCpuLoad { get; private set; } = "-";
    [ObservableProperty] public partial string SideGpuTemp { get; private set; } = "-";
    [ObservableProperty] public partial string SideGpuLoad { get; private set; } = "-";

    partial void OnSelectedNavChanged(NavItem value)
    {
        CurrentPage = value.Page;
        // A comparação lê os resultados de agora ao abrir a aba.
        (value.Page as CompareViewModel)?.Refresh();
        (value.Page as EstimateViewModel)?.Refresh();
        (value.Page as GpuViewModel)?.Tuning?.Refresh();
        (value.Page as OcGuideViewModel)?.Refresh();
        if (value.Page is DriversViewModel d)
            _ = d.LoadAsync();
    }

    public void UpdateStatus(SensorSnapshot s)
    {
        SideCpuTemp = Short(SensorPicker.CpuTemp(s), "°C");
        SideCpuLoad = Short(SensorPicker.CpuLoad(s), "%");
        SideGpuTemp = Short(SensorPicker.GpuTemp(s), "°C");
        SideGpuLoad = Short(SensorPicker.GpuLoad(s), "%");
    }

    /// <summary>Troca entre tema claro e escuro (salva e aplica na hora; montado no App). Devolve o tema novo.</summary>
    public Func<string>? ToggleThemeAction { get; init; }

    [ObservableProperty] public partial string ThemeButtonText { get; set; } = "TEMA CLARO";

    [RelayCommand]
    private void ToggleTheme()
    {
        if (ToggleThemeAction?.Invoke() is { } theme)
            ThemeButtonText = theme == "claro" ? "TEMA ESCURO" : "TEMA CLARO";
    }

    /// <summary>Gera o relatório HTML e devolve o caminho do arquivo (montado no App).</summary>
    public Func<string>? MakeReport { get; init; }

    /// <summary>Mostra o arquivo na pasta (Explorer), sem abrir o navegador como administrador.</summary>
    public Action<string>? RevealFile { get; init; }

    /// <summary>Anota no log um erro ao gerar o relatório (montado no App).</summary>
    public Action<Exception>? LogReportError { get; init; }

    [ObservableProperty] public partial string? ReportText { get; private set; }

    /// <summary>
    /// Gera fora da tela (lê WMI e os arquivos salvos). Qualquer erro vira mensagem e vai para o log: o botão nunca
    /// "não faz nada".
    /// </summary>
    [RelayCommand]
    private async Task ReportAsync()
    {
        if (MakeReport is null)
            return;
        ReportText = "Gerando o relatório...";
        try
        {
            var file = await Task.Run(MakeReport);
            ReportText = "Relatório salvo. Abra o arquivo no navegador.";
            RevealFile?.Invoke(file);
        }
        catch (Exception ex)
        {
            LogReportError?.Invoke(ex);
            ReportText = ex is IOException or UnauthorizedAccessException
                ? "Não foi possível salvar o relatório agora. Tente de novo."
                : "Não deu para gerar o relatório: " + ex.Message;
        }
    }

    private static string Short(double? v, string unit) => v is null ? "-" : Units.Format(v, unit);

    [RelayCommand]
    private async Task InstallPawnIoAsync()
    {
        if (pawnIo is null)
            return;
        IsInstallingPawnIo = true;
        PawnIoText = "Instalando o PawnIO… siga a janela do instalador.";
        try
        {
            PawnIoText = await pawnIo.InstallAsync(CancellationToken.None) switch
            {
                DriverInstallResult.Installed => "PawnIO instalado. Feche e abra o AfsBench de novo para ler a temperatura do processador.",
                DriverInstallResult.InstallerRejected => "O instalador do PawnIO na pasta do programa não tem a assinatura oficial e não foi executado.",
                DriverInstallResult.OpenedWebsite => "Abri o site oficial do PawnIO para você baixar e instalar.",
                _ => "A instalação do PawnIO não foi concluída.",
            };
        }
        catch (Exception)
        {
            PawnIoText = "A instalação do PawnIO não foi concluída.";
        }
        finally
        {
            IsInstallingPawnIo = false;
        }
    }
}
