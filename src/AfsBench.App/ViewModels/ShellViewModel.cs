using AfsBench.Core.Drivers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IDriverInstaller? pawnIo;
    private readonly GamesViewModel? games;
    // Última aba aberta em cada área: voltar para a área abre onde estava.
    private readonly Dictionary<NavArea, NavTab> lastTab = new(ReferenceEqualityComparer.Instance);

    public ShellViewModel(Func<bool> isElevated, HardwareViewModel hardware, SensorsViewModel sensors,
        IDriverInstaller? pawnIo = null, TestsViewModel? tests = null, MemoryViewModel? memory = null, GamesViewModel? games = null,
        BenchmarksViewModel? benchmarks = null, OptimizationViewModel? optimization = null, OverviewViewModel? overview = null,
        GpuViewModel? gpu = null, NetworkViewModel? network = null, BatteryViewModel? battery = null, AppsViewModel? apps = null,
        LibraryViewModel? library = null, CompareViewModel? compare = null, EstimateViewModel? estimate = null, DriversViewModel? drivers = null,
        OcGuideViewModel? ocGuide = null)
    {
        this.pawnIo = pawnIo;
        this.games = games;
        Hardware = hardware;
        Sensors = sensors;
        Tests = tests;
        var elevated = isElevated();
        ShowAdminWarning = !elevated;
        // Sem administrador o aviso de admin já explica a falta dos sensores; não empilha dois avisos.
        ShowPawnIoWarning = elevated && pawnIo is not null && !pawnIo.IsInstalled();

        // A tela que não veio (nos testes, por exemplo) simplesmente não vira aba; área sem aba nenhuma some do dock.
        var areas = new NavArea[]
        {
            // Sem a tela inicial, Início aponta para Hardware.
            new("Início", "home", [new("Início", (ObservableObject?)overview ?? hardware)]),
            new("Hardware", "cpu", Tabs(("Peças", hardware, null), ("Sensores", sensors, null), ("Placa de vídeo", gpu, null),
                ("Bateria", battery, null))),
            new("Testes", "thermometer", Tabs(("Ao vivo", tests, null), ("Memória RAM", memory, null))),
            new("Benchmarks", "gauge", Tabs(("Benchmarks", benchmarks, null), ("Resultados", compare, null))),
            // Agora, Overlay e Histórico são partes da mesma tela de jogos.
            new("Jogos", "gamepad", Tabs(("Agora", games, "agora"), ("Overlay", games, "overlay"), ("Histórico", games, "historico"),
                ("Biblioteca", library, null), ("FPS esperado", estimate, null))),
            new("Ferramentas", "wrench", Tabs(("Otimização", optimization, null), ("Rede", network, null), ("Programas", apps, null),
                ("Drivers", drivers, null), ("Overclock na BIOS", ocGuide, null))),
        };
        Areas = [.. areas.Where(a => a.Tabs.Count > 0)];
        SelectedArea = Areas[0];

        if (games is not null)
            games.PropertyChanged += (_, e) =>
            {
                // Um botão dentro da tela de jogos (por exemplo "Trocar modelo") troca a parte: a pílula acompanha.
                if (e.PropertyName == nameof(GamesViewModel.Tab))
                {
                    if (SelectedTab?.Page == games && SelectedTab.Section != games.Tab
                        && SelectedArea.Tabs.FirstOrDefault(t => t.Page == games && t.Section == games.Tab) is { } tab)
                        SelectedTab = tab;
                }
                // O aviso do relatório de jogos aparece junto do dock.
                else if (e.PropertyName == nameof(GamesViewModel.ReportText) && games.ReportText is { } text)
                    ReportText = text;
            };
    }

    private static List<NavTab> Tabs(params (string Title, ObservableObject? Page, string? Section)[] items) =>
        [.. items.Where(x => x.Page is not null).Select(x => new NavTab(x.Title, x.Page!, x.Section))];

    public HardwareViewModel Hardware { get; }
    /// <summary>Tela de jogos, para o menu de relatório do dock listar os jogos.</summary>
    public GamesViewModel? Games => games;
    public SensorsViewModel Sensors { get; }
    public TestsViewModel? Tests { get; }

    /// <summary>Itens do dock, na ordem: Início, Hardware, Testes, Benchmarks, Jogos e Ferramentas.</summary>
    public IReadOnlyList<NavArea> Areas { get; }

    public bool ShowAdminWarning { get; }
    public string AdminWarningText => "Sem permissão de administrador: temperaturas de CPU e da placa-mãe não vão aparecer.";

    public bool ShowPawnIoWarning { get; }
    [ObservableProperty] public partial string PawnIoText { get; private set; } =
        "Driver PawnIO não instalado: sem temperatura do processador e sem sensores da placa-mãe.";
    [ObservableProperty] public partial bool IsInstallingPawnIo { get; private set; }

    private NavArea selectedArea = null!;
    private NavTab? selectedTab;

    /// <summary>Item ativo do dock. Trocar de área abre a última aba dela (ou a primeira).</summary>
    public NavArea SelectedArea
    {
        get => selectedArea;
        set
        {
            // Avisa a troca da área antes de escolher a aba: as pílulas já trocaram de lista quando a aba chega.
            if (value is null || !SetProperty(ref selectedArea, value))
                return;
            SelectedTab = lastTab.TryGetValue(value, out var tab) ? tab : value.Tabs[0];
        }
    }

    /// <summary>Aba ativa da área. Aba que não é desta área (ou vazia) é ignorada.</summary>
    public NavTab? SelectedTab
    {
        get => selectedTab;
        set
        {
            // A lista das pílulas limpa a seleção quando troca de área; ignora, e a página continua a mesma.
            if (value is null || !SelectedArea.Tabs.Contains(value))
                return;
            if (SetProperty(ref selectedTab, value))
                OnTabChanged(value);
        }
    }

    [ObservableProperty] public partial ObservableObject? CurrentPage { get; private set; }

    /// <summary>Nomes no dock: em tela estreita (1366, por exemplo) ficam só os ícones.</summary>
    public static bool ShowDockLabels(double width) => width >= 1500;

    /// <summary>Se o dock mostra os nomes agora. A janela atualiza pela largura com <see cref="ShowDockLabels"/>.</summary>
    [ObservableProperty] public partial bool DockLabels { get; set; }

    /// <summary>Gaveta de Configurações, aberta pelo pincel do dock (a gaveta vem na Tarefa 6).</summary>
    [ObservableProperty] public partial bool IsSettingsOpen { get; set; }

    [RelayCommand]
    private void OpenSettings() => IsSettingsOpen = !IsSettingsOpen;

    /// <summary>Menu pequeno do ícone de relatório no dock.</summary>
    [ObservableProperty] public partial bool ReportMenuOpen { get; set; }

    private void OnTabChanged(NavTab value)
    {
        lastTab[SelectedArea] = value;
        if (value.Section is { } section && value.Page is GamesViewModel g)
            g.Tab = section;
        if (ReferenceEquals(CurrentPage, value.Page))
            return;
        CurrentPage = value.Page;
        // A comparação lê os resultados de agora ao abrir a aba.
        (value.Page as CompareViewModel)?.Refresh();
        (value.Page as EstimateViewModel)?.Refresh();
        (value.Page as GpuViewModel)?.Tuning?.Refresh();
        (value.Page as OcGuideViewModel)?.Refresh();
        if (value.Page is DriversViewModel d)
            _ = d.LoadAsync();
    }

    /// <summary>Abre a área e a aba de uma página (arrastar um arquivo para a janela, por exemplo).</summary>
    public void ShowPage(ObservableObject page)
    {
        foreach (var area in Areas)
            if (area.Tabs.FirstOrDefault(t => t.Page == page) is { } tab)
            {
                SelectedArea = area;
                SelectedTab = tab;
                return;
            }
    }

    /// <summary>Gera o relatório HTML e devolve o caminho do arquivo (montado no App).</summary>
    public Func<string>? MakeReport { get; init; }

    /// <summary>Mostra o arquivo na pasta (Explorer), sem abrir o navegador como administrador.</summary>
    public Action<string>? RevealFile { get; init; }

    /// <summary>Anota no log um erro ao gerar o relatório (montado no App).</summary>
    public Action<Exception>? LogReportError { get; init; }

    [ObservableProperty] public partial string? ReportText { get; private set; }

    /// <summary>
    /// Relatório completo. Gera fora da tela (lê WMI e os arquivos salvos). Qualquer erro vira mensagem e vai para o
    /// log: o item nunca "não faz nada".
    /// </summary>
    [RelayCommand]
    private async Task ReportAsync()
    {
        ReportMenuOpen = false;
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

    /// <summary>Relatório de jogos (o mesmo que a tela de jogos já gerava). Sem escolha, sai com todos os jogos.</summary>
    [RelayCommand(CanExecute = nameof(CanGamesReport))]
    private async Task GamesReportAsync(ReportGameChoice? choice)
    {
        ReportMenuOpen = false;
        if (games is not null)
            await games.ExportReportCommand.ExecuteAsync(choice);
    }

    private bool CanGamesReport() => games?.CanReport == true;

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
