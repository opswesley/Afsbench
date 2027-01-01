using AfsBench.Core.Drivers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IDriverInstaller? pawnIo;
    private readonly GamesViewModel? games;
    private readonly OptimizationViewModel? optimization;
    private readonly NetworkViewModel? network;
    private readonly DriversViewModel? drivers;
    private readonly AppsViewModel? apps;
    // Instalações pedidas pelo chat que ainda não terminaram.
    private int installingPrograms;

    /// <summary>
    /// Há algo que fechar o programa agora interromperia ou desfaria (a atualização automática espera a próxima abertura).
    /// Testes, benchmarks e partidas o App confere à parte.
    /// </summary>
    public bool HasWorkInProgress =>
        IsSettingsOpen || IsInstallingPawnIo || installingPrograms > 0
        || optimization is { IsOn: true } or { IsBusy: true }
        || games?.RamMode is { IsOn: true } or { IsBusy: true }
        || drivers?.IsBusy == true || apps?.IsBusy == true || network?.IsBusy == true;
    private readonly OverviewViewModel? overview;
    // Última aba aberta em cada área: voltar para a área abre onde estava.
    private readonly Dictionary<NavArea, NavTab> lastTab = new(ReferenceEqualityComparer.Instance);

    public ShellViewModel(Func<bool> isElevated, HardwareViewModel hardware, SensorsViewModel sensors,
        IDriverInstaller? pawnIo = null, TestsViewModel? tests = null, MemoryViewModel? memory = null, GamesViewModel? games = null,
        BenchmarksViewModel? benchmarks = null, OptimizationViewModel? optimization = null, OverviewViewModel? overview = null,
        GpuViewModel? gpu = null, NetworkViewModel? network = null, BatteryViewModel? battery = null, AppsViewModel? apps = null,
        LibraryViewModel? library = null, CompareViewModel? compare = null, EstimateViewModel? estimate = null, DriversViewModel? drivers = null,
        OcGuideViewModel? ocGuide = null, AssistantViewModel? assistant = null)
    {
        this.pawnIo = pawnIo;
        Assistant = assistant;
        if (assistant is not null)
        {
            assistant.ConfirmDetail = ConfirmDetail;
            assistant.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(AssistantViewModel.Enabled))
                    OnPropertyChanged(nameof(ShowBubble));
            };
        }
        this.games = games;
        this.optimization = optimization;
        this.network = network;
        this.drivers = drivers;
        this.apps = apps;
        this.overview = overview;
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
                ("Biblioteca", library, null), ("FPS esperado", estimate, null), ("Modo RAM", games?.RamMode is null ? null : games, "ram"))),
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
                    ShowReportText(text, stays: text.EndsWith("...", StringComparison.Ordinal));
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

    /// <summary>O PawnIO acabou de ser instalado: o aviso passa a pedir para reiniciar o AfsBench (com um botão que faz isso).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CanInstallPawnIo))] public partial bool PawnIoJustInstalled { get; private set; }
    public bool CanInstallPawnIo => !PawnIoJustInstalled;

    /// <summary>Fecha o AfsBench e abre de novo (ligado pelo App; null nos testes).</summary>
    public Action? RestartApp { get; init; }

    [RelayCommand]
    private void RestartNow() => RestartApp?.Invoke();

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

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ShowAreaHeader))]
    public partial ObservableObject? CurrentPage { get; private set; }

    /// <summary>O Início tem o próprio topo (título, selo e as redes): ali o título da área some.</summary>
    public bool ShowAreaHeader => CurrentPage is not OverviewViewModel;

    /// <summary>Tamanho da letra dos nomes do dock: os nomes aparecem sempre, embaixo dos ícones, e ficam menores em tela estreita (1366, por exemplo).</summary>
    public static double DockFontSize(double width) => width >= 1500 ? 12.5 : 11;

    /// <summary>Letra dos nomes do dock agora. A janela atualiza pela largura com <see cref="DockFontSize"/>.</summary>
    [ObservableProperty] public partial double DockLabelSize { get; set; } = 12.5;

    /// <summary>
    /// Gaveta de Configurações, aberta pelo pincel do dock. Abrir monta um painel novo (com as configurações de
    /// agora); fechar sem Aplicar (clique fora, X, Esc ou o pincel de novo) conta como Cancelar e volta a prévia.
    /// </summary>
    [ObservableProperty] public partial bool IsSettingsOpen { get; set; }

    [RelayCommand]
    private void OpenSettings() => IsSettingsOpen = !IsSettingsOpen;

    /// <summary>Monta o painel de Configurações (no App, com as configurações salvas e a prévia do tema).</summary>
    public Func<SettingsPanelViewModel>? MakeSettings { get; init; }

    /// <summary>Painel aberto na gaveta; null com a gaveta fechada.</summary>
    [ObservableProperty] public partial SettingsPanelViewModel? Settings { get; private set; }

    partial void OnIsSettingsOpenChanged(bool value)
    {
        if (value)
        {
            if (MakeSettings is null)
                return;
            var panel = MakeSettings();
            panel.Closed += () =>
            {
                if (ReferenceEquals(Settings, panel))
                    IsSettingsOpen = false;
            };
            Settings = panel;
        }
        else if (Settings is { } panel)
        {
            Settings = null;
            if (!panel.IsFinished)
                panel.CancelCommand.Execute(null);
        }
    }

    /// <summary>
    /// Tecla da escuta do teclado. Com o painel esperando uma tecla nova, ele fica com ela e devolve true; senão a
    /// tecla segue para a tela de jogos.
    /// </summary>
    public bool TakeKey(int vk) => Settings?.OnKey(vk) == true;

    /// <summary>Menu pequeno do ícone de relatório no dock.</summary>
    [ObservableProperty] public partial bool ReportMenuOpen { get; set; }

    // ---- Tela de carregamento na abertura: cobre os segundos em que os sensores e as peças ainda estão sendo lidos ----

    /// <summary>A tela "Carregando" está por cima (só na abertura).</summary>
    [ObservableProperty] public partial bool LoadingVisible { get; private set; }
    /// <summary>De 0 a 100.</summary>
    [ObservableProperty] public partial double LoadingPercent { get; private set; }
    [ObservableProperty] public partial string LoadingText { get; private set; } = "";

    private readonly HashSet<string> loadingDone = [];
    private IReadOnlyList<(string Key, string Text, int Weight)> loadingSteps = [];
    private TimeSpan loadingExpected = TimeSpan.FromSeconds(9);
    private TimeSpan loadingElapsed;

    /// <summary>
    /// Mostra a tela de carregamento com as etapas (chave, texto mostrado enquanto ela carrega, peso na barra).
    /// <paramref name="expected"/> é quanto a abertura costuma levar (a da última vez): a barra anda com o tempo até lá,
    /// em vez de ficar parada esperando uma etapa demorada. Ela some quando todas terminam
    /// (<see cref="LoadingStepDone"/>) ou em <see cref="FinishLoading"/>.
    /// </summary>
    public void BeginLoading(IReadOnlyList<(string Key, string Text, int Weight)> steps, TimeSpan? expected = null)
    {
        loadingSteps = steps;
        loadingDone.Clear();
        loadingElapsed = TimeSpan.Zero;
        if (expected is { } e && e > TimeSpan.Zero)
            loadingExpected = e;
        loadingTarget = 0;
        loadingHold = 0;
        loadingFinishing = false;
        LoadingPercent = 0;
        LoadingVisible = steps.Count > 0;
        UpdateLoading();
    }

    /// <summary>Quanto a barra sobe, no máximo, a cada passo (10 por segundo): 15% por segundo, sem pulos.</summary>
    public const double LoadingStepMax = 1.5;

    /// <summary>No fim (tudo pronto), a barra completa suave (anda mais rápido no começo e no mínimo 3% por passo) e fica um instante em 100% antes de sair.</summary>
    public const double LoadingFinishMinStep = 3;

    /// <summary>Quantos passos (de 0,1 s) a barra fica em 100% mostrando "Pronto!" antes da tela sair.</summary>
    public const int LoadingHoldTicks = 5;

    private int loadingHold;

    private double loadingTarget;
    private bool loadingFinishing;

    /// <summary>
    /// Passou tempo desde o começo da abertura (chamado pelo App 10 vezes por segundo): a barra sobe aos poucos até
    /// onde o tempo e as etapas prontas deixam, nunca pulando. Com tudo pronto, completa e a tela sai.
    /// </summary>
    public void LoadingTick(TimeSpan elapsed)
    {
        if (!LoadingVisible)
            return;
        loadingElapsed = elapsed;
        UpdateLoading();
        var step = loadingFinishing ? Math.Max(LoadingFinishMinStep, (100 - LoadingPercent) / 5) : LoadingStepMax;
        LoadingPercent = Math.Min(loadingTarget, LoadingPercent + step);
        if (loadingFinishing && LoadingPercent >= 100 && ++loadingHold >= LoadingHoldTicks)
            LoadingVisible = false;
    }

    /// <summary>
    /// Quanto da parte que falta a barra já mostra, pelo tempo: anda em ritmo constante até o tempo esperado (chega a
    /// 90%) e, se passar disso, continua subindo cada vez mais devagar sem chegar a 100% (só o fim de verdade chega).
    /// </summary>
    public static double TimeShare(TimeSpan elapsed, TimeSpan expected)
    {
        var f = expected > TimeSpan.Zero ? elapsed / expected : 1;
        return f <= 1 ? 0.9 * f : 0.9 + 0.09 * (1 - Math.Exp(-(f - 1)));
    }

    /// <summary>Uma etapa terminou (chave desconhecida ou repetida é ignorada).</summary>
    public void LoadingStepDone(string key)
    {
        if (!LoadingVisible || !loadingSteps.Any(s => s.Key == key) || !loadingDone.Add(key))
            return;
        // Tudo pronto: a barra completa nos próximos passos (sem pular de uma vez) e a tela sai.
        loadingFinishing = loadingSteps.All(s => loadingDone.Contains(s.Key));
        UpdateLoading();
    }

    /// <summary>Passou do tempo: a barra completa até 100% do mesmo jeito suave e a tela sai (o que faltar termina por trás).</summary>
    public void FinishLoading()
    {
        if (!LoadingVisible)
            return;
        loadingFinishing = true;
        UpdateLoading();
    }

    private void UpdateLoading()
    {
        if (loadingFinishing)
        {
            loadingTarget = 100;
            LoadingText = "Pronto!";
            return;
        }
        var total = Math.Max(1, loadingSteps.Sum(s => s.Weight));
        var done = 100.0 * loadingSteps.Where(s => loadingDone.Contains(s.Key)).Sum(s => s.Weight) / total;
        // Até onde a barra pode ir: o tempo leva até perto do fim, e as etapas prontas garantem pelo menos a parte delas.
        var byTime = 100.0 * TimeShare(loadingElapsed, loadingExpected);
        loadingTarget = Math.Max(loadingTarget, Math.Min(99, Math.Max(done, byTime)));
        LoadingText = loadingSteps.FirstOrDefault(s => !loadingDone.Contains(s.Key)).Text ?? "Quase pronto...";
    }

    private void OnTabChanged(NavTab value)
    {
        lastTab[SelectedArea] = value;
        Sensors.IsShown = value.Page is SensorsViewModel;
        if (overview is not null)
            overview.IsShown = value.Page is OverviewViewModel;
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
        (value.Page as BenchmarksViewModel)?.RefreshParts();
        (value.Page as BenchmarksViewModel)?.RefreshAi();
        (value.Page as AssistantViewModel)?.Refresh();
        if (value.Page is DriversViewModel d)
            _ = d.LoadAsync();
    }

    // ---- Balão do assistente (IA opcional): botão num canto da janela que abre a conversa ----

    public AssistantViewModel? Assistant { get; }

    /// <summary>O botão só existe com a IA ligada nos Ajustes.</summary>
    public bool ShowBubble => Assistant is { Enabled: true };

    /// <summary>Painel aberto (true) ou só o ícone (false).</summary>
    [ObservableProperty] public partial bool BubbleOpen { get; set; }

    /// <summary>Onde o balão está, de 0 a 1 da área livre da janela (a tela arrasta e guarda aqui).</summary>
    public double BubbleX { get; set; } = 1;

    public double BubbleY { get; set; } = 0.8;

    /// <summary>Grava a posição do balão (montado no App).</summary>
    public Action<double, double>? SaveBubblePosition { get; init; }

    /// <summary>A tela soltou o balão em outro lugar.</summary>
    public void BubbleDropped(double x, double y)
    {
        BubbleX = x;
        BubbleY = y;
        SaveBubblePosition?.Invoke(x, y);
    }

    [RelayCommand]
    private void ToggleBubble()
    {
        BubbleOpen = !BubbleOpen;
        if (BubbleOpen)
            Assistant?.Refresh();
    }

    /// <summary>Liga o Modo leve (montado no App). Devolve o texto para o chat.</summary>
    public Func<string>? EnableLightMode { get; init; }
    public Func<string>? DisableLightMode { get; init; }

    /// <summary>Muda o tema do programa ("escuro", "claro" ou "sistema"), grava e aplica. Montado no App.</summary>
    public Func<string, string>? SetTheme { get; init; }

    /// <summary>Lê agora quais programas mais ocupam memória (montado no App).</summary>
    public Func<IReadOnlyList<AfsBench.Core.Games.ProcessMemory>>? ReadMemoryHogs { get; init; }

    /// <summary>Programas que o usuário marcou como "deixar aberto" no Modo RAM (a análise nunca manda fechar esses).</summary>
    public Func<IReadOnlyList<string>>? KeepOpenPrograms { get; init; }

    /// <summary>Instala programas da lista fechada (winget). Montado no App; nulo nos testes.</summary>
    public AfsBench.Core.Programs.IProgramInstaller? ProgramInstaller { get; init; }

    private static readonly Dictionary<string, (string Area, string Tab)> AiGoTo = new()
    {
        ["abrir_hardware"] = ("Hardware", "Peças"), ["abrir_sensores"] = ("Hardware", "Sensores"),
        ["abrir_testes"] = ("Testes", "Ao vivo"), ["abrir_benchmarks"] = ("Benchmarks", "Benchmarks"),
        ["abrir_resultados"] = ("Benchmarks", "Resultados"), ["abrir_jogos"] = ("Jogos", "Agora"),
        ["abrir_historico_jogos"] = ("Jogos", "Histórico"), ["abrir_overlay"] = ("Jogos", "Overlay"),
        ["abrir_fps_esperado"] = ("Jogos", "FPS esperado"), ["abrir_otimizacao"] = ("Ferramentas", "Otimização"),
        ["abrir_modo_ram"] = ("Jogos", "Modo RAM"), ["abrir_rede"] = ("Ferramentas", "Rede"), ["abrir_drivers"] = ("Ferramentas", "Drivers"),
    };

    /// <summary>O que o cartão de confirmação mostra a mais: o DNS que será aplicado ou o perfil do teste.</summary>
    private string? ConfirmDetail(AfsBench.Core.Ai.AiAction action) => action.Id switch
    {
        "aplicar_dns_melhor" when network?.DnsList.FirstOrDefault(d => d.IsBest) is { } best => $"O DNS escolhido é o {best.Name}.",
        "iniciar_teste" when Tests?.Selected is { } profile => $"O perfil selecionado é: {profile.Name}.",
        _ => null,
    };

    private bool analyzingMemory, checkingDriver;

    /// <summary>
    /// Faz uma ação da lista que a IA sugeriu e a pessoa clicou (as que mudam o PC já passaram pelas confirmações do chat).
    /// Devolve um texto curto para o chat, ou null quando só abriu a tela.
    /// </summary>
    public string? RunAiAction(AfsBench.Core.Ai.AiAction action)
    {
        switch (action.Id)
        {
            case "ligar_modo_leve":
                return EnableLightMode?.Invoke() ?? "Não consegui ligar o Modo leve agora.";
            case "desligar_modo_leve":
                return DisableLightMode?.Invoke() ?? "Não consegui desligar o Modo leve agora.";
            case "ligar_overlay" or "desligar_overlay":
                if (games is null)
                    return "O overlay não está disponível neste PC.";
                games.OverlayEnabled = action.Id == "ligar_overlay";
                return games.OverlayEnabled ? "Pronto, liguei o overlay. Ele aparece quando um jogo abrir." : "Pronto, desliguei o overlay.";
            case "exibir_overlay":
                if (games is null)
                    return "O overlay não está disponível neste PC.";
                games.PreviewCommand.Execute(null);
                return "Pronto, mostrei o overlay na tela. Para ajustar o modelo e o canto, abra a tela do Overlay.";
            case "instalar_sensores":
                if (pawnIo is null)
                    return "Não tenho o instalador do componente neste PC.";
                if (IsInstallingPawnIo)
                    return "A instalação já está em andamento. Espere a operação atual terminar.";
                if (pawnIo.IsInstalled())
                    return "O componente dos sensores já está instalado.";
                _ = Safely(InstallPawnIoCommand.ExecuteAsync(null), "instalar o PawnIO");
                return "Abri a instalação. Siga a janela do instalador. Quando terminar, feche e abra o AfsBench de novo.";
            case "analisar_memoria":
                if (ReadMemoryHogs is null)
                    return "Não consigo ver os programas abertos neste PC.";
                if (analyzingMemory)
                    return "Já estou olhando a memória. Espere um instante.";
                _ = Safely(AnalyzeMemoryOnceAsync(), "analisar a memória");
                return "Certo, estou olhando quais programas estão usando a memória agora.";
            case "tema_escuro":
                return SetTheme?.Invoke("escuro") ?? "Não consegui mudar o tema agora.";
            case "tema_claro":
                return SetTheme?.Invoke("claro") ?? "Não consegui mudar o tema agora.";
            case "tema_windows":
                return SetTheme?.Invoke("sistema") ?? "Não consegui mudar o tema agora.";
            case "gravar" or "parar_gravacao":
                if (games is null)
                    return "A gravação não está disponível neste PC.";
                if (action.Id == "gravar" == games.IsRecording)
                    return games.IsRecording ? "Já estou gravando." : "Não tem gravação rodando.";
                games.ToggleCaptureCommand.Execute(null);
                return action.Id == "gravar" ? "Pedi para começar a gravar. Isso só funciona com um jogo aberto." : "Pedi para parar a gravação.";
            case "testar_rede":
                return StartNetworkTest();
            case "testar_dns":
                return StartDnsTest();
            case "aplicar_dns_melhor":
                if (network?.DnsList.FirstOrDefault(d => d.IsBest) is not { } best)
                    return "Ainda não testei os DNS. Quer que eu teste agora?";
                if (best.IsCurrent)
                    return $"O {best.Name} já é o DNS em uso.";
                GoTo("Ferramentas", "Rede");
                network.ApplyCommand.Execute(best);
                return network.Message ?? $"Pedi para trocar o DNS para {best.Name}.";
            case "voltar_dns":
                if (network is null || !network.CanRestore)
                    return "Não tenho um DNS anterior guardado para voltar.";
                network.RestoreOriginalCommand.Execute(null);
                return network.Message ?? "Pedi para voltar o DNS.";
            case "verificar_driver_video":
                return StartDriverCheck();
            case "instalar_driver_video":
                if (drivers?.IsBusy == true)
                    return "A tela de Drivers está ocupada. Espere a operação atual terminar e peça de novo.";
                if (drivers?.Main is not { CanInstall: true } main)
                    return "Primeiro preciso verificar o driver. Peça para eu verificar o driver de vídeo.";
                GoTo("Ferramentas", "Drivers");
                _ = Safely(drivers.InstallCommand.ExecuteAsync(main), "atualizar o driver");
                return "Estou baixando o driver oficial e abrindo o instalador. Acompanhe na tela Drivers.";
            case "abrir_suporte_placa_mae":
                if (drivers is null)
                    return "A tela de Drivers não está disponível neste PC.";
                _ = Safely(OpenBoardSupportAsync(), "abrir o suporte da placa-mãe");
                return "Abrindo a página de suporte da sua placa-mãe.";
            case "iniciar_teste":
                if (Tests is null)
                    return "O teste de estresse não está disponível neste PC.";
                GoTo("Testes", "Ao vivo");
                if (!Tests.StartCommand.CanExecute(null))
                    return "Não deu para começar agora: já tem um teste ou outra medição rodando.";
                Tests.StartCommand.Execute(null);
                return "Comecei o teste de estresse. A proteção de temperatura segue valendo. Acompanhe na tela Testes e, se quiser parar, é só pedir ou usar o botão Parar.";
            case "parar_teste":
                if (Tests is null || !Tests.StopCommand.CanExecute(null))
                    return "Não tem nenhum teste rodando agora.";
                Tests.StopCommand.Execute(null);
                return "Pedi para parar o teste.";
            case "limpar_ram":
                if (optimization is null || !optimization.CanPurgeMemory)
                    return "Não consigo limpar a memória neste PC.";
                optimization.PurgeMemoryCommand.Execute(null);
                return "Pedi para limpar a memória. O resultado aparece na tela Otimização.";
            case "desligar_modo_jogo":
                if (optimization is null || !optimization.IsOn)
                    return "O Modo jogo já está desligado.";
                optimization.TurnOffCommand.Execute(null);
                return "Pedi para desligar o Modo jogo. O resultado aparece na tela Otimização.";
        }

        if (action.Id.StartsWith("overlay_canto_", StringComparison.Ordinal) || action.Id.StartsWith("overlay_cor_", StringComparison.Ordinal))
            return ChangeOverlay(action.Id);
        if (AfsBench.Core.Programs.Installables.FromActionId(action.Id) is { } program)
            return StartInstall(program);
        if (!AiGoTo.TryGetValue(action.Id, out var to))
            return null;
        return GoTo(to.Area, to.Tab);
    }

    private static readonly Dictionary<string, AfsBench.Core.Settings.OverlayCorner> OverlayCorners = new()
    {
        ["overlay_canto_se"] = AfsBench.Core.Settings.OverlayCorner.SuperiorEsquerdo, ["overlay_canto_sd"] = AfsBench.Core.Settings.OverlayCorner.SuperiorDireito,
        ["overlay_canto_ie"] = AfsBench.Core.Settings.OverlayCorner.InferiorEsquerdo, ["overlay_canto_id"] = AfsBench.Core.Settings.OverlayCorner.InferiorDireito,
        ["overlay_canto_topo"] = AfsBench.Core.Settings.OverlayCorner.TopoCentro, ["overlay_canto_base"] = AfsBench.Core.Settings.OverlayCorner.BaseCentro,
    };

    private static readonly Dictionary<string, string> OverlayColors = new()
    {
        ["overlay_cor_roxo"] = "#B06BFF", ["overlay_cor_verde"] = "#2CF58E", ["overlay_cor_azul"] = "#29C8FF",
        ["overlay_cor_laranja"] = "#FF8A1F", ["overlay_cor_rosa"] = "#FF3D6E",
    };

    /// <summary>Posição e cor do overlay a pedido: só guarda nos ajustes do overlay (nada no Windows).</summary>
    private string ChangeOverlay(string id)
    {
        if (games is null)
            return "O overlay não está disponível neste PC.";
        if (OverlayCorners.TryGetValue(id, out var corner))
        {
            games.Corner = corner;
            return "Pronto, mudei a posição do overlay. Para ver agora, peça para eu exibir o overlay.";
        }

        if (OverlayColors.TryGetValue(id, out var hex))
        {
            games.SetAccentCommand.Execute(hex);
            return "Pronto, mudei a cor do overlay. Para ver agora, peça para eu exibir o overlay.";
        }

        return "Não conheço essa opção do overlay.";
    }

    private static string Tile(string label, TileRow t) =>
        t.Value is null ? $"{label}: sem leitura" : $"{label}: {t.Value} {t.Unit}" + (string.IsNullOrEmpty(t.Sub) ? "" : $" ({t.Sub})");

    /// <summary>Ação pedida no chat que roda por trás: se der erro, a pessoa é avisada em vez de ficar sem resposta.</summary>
    private async Task Safely(Task work, string what)
    {
        try { await work; }
        catch (OperationCanceledException) { }
        catch (Exception) { Assistant?.Post($"Não consegui {what}: deu um erro aqui. Tente de novo pela tela do programa."); }
    }

    private async Task AnalyzeMemoryOnceAsync()
    {
        analyzingMemory = true;
        try { await AnalyzeMemoryAsync(); }
        finally { analyzingMemory = false; }
    }

    private async Task AnalyzeMemoryAsync()
    {
        IReadOnlyList<AfsBench.Core.Games.ProcessMemory> hogs;
        try
        {
            hogs = await Task.Run(ReadMemoryHogs!);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            Assistant?.Post("Não consegui ler os programas abertos agora.");
            return;
        }

        if (hogs.Count == 0)
        {
            Assistant?.Post("Não achei programas ocupando memória para mostrar.");
            return;
        }

        Assistant?.Post("Programas que mais usam a memória agora:\n" + string.Join("\n", AfsBench.Core.Games.RamPrograms.Lines(hogs, KeepOpenPrograms?.Invoke()).Select(l => "- " + l)));
        if (Assistant is not null)
            await Assistant.EvaluateAsync(AfsBench.Core.Games.RamPrograms.ForAi(hogs, KeepOpenPrograms?.Invoke()),
                "Analise esta lista junto com o uso de memória de agora: diga quais programas vale fechar (com o tamanho) e quais são do sistema e não devem ser fechados. Se fechar não resolver, diga que o caso é mais RAM.");
    }

    private string StartNetworkTest()
    {
        if (network is null)
            return "A tela de Rede não está disponível neste PC.";
        GoTo("Ferramentas", "Rede");
        // Os dois testes têm comandos separados: com um rodando, o outro "pode" rodar mas volta na hora.
        if (network.IsBusy || !network.TestConnectionCommand.CanExecute(null))
            return "Já tem um teste de rede rodando. Espere ele terminar.";
        _ = Safely(RunNetworkTestAsync(), "testar a rede");
        return "Certo, estou testando a conexão. Leva uns 25 segundos.";
    }

    private async Task RunNetworkTestAsync()
    {
        await network!.TestConnectionCommand.ExecuteAsync(null);
        if (!network.HasResult)
        {
            Assistant?.Post(network.Message ?? "O teste de conexão não terminou.");
            return;
        }

        var data = string.Join("\n", $"{network.VerdictTitle}: {network.VerdictHeadline}", Tile("Ping", network.PingTile), Tile("Oscilação (jitter)", network.JitterTile),
            Tile("Perda de pacotes", network.LossTile), Tile("Download", network.DownloadTile), Tile("Upload", network.UploadTile), Tile("Ping com a internet cheia", network.LoadedTile));
        Assistant?.Post("Terminei o teste da conexão:\n" + data);
        if (Assistant is not null)
            await Assistant.EvaluateAsync(data, "Avalie este teste de conexão para jogar online e fazer live. Se fizer sentido, ofereça testar os DNS.");
    }

    private string StartDnsTest()
    {
        if (network is null)
            return "A tela de Rede não está disponível neste PC.";
        GoTo("Ferramentas", "Rede");
        if (network.IsBusy || !network.TestAllDnsCommand.CanExecute(null))
            return "Já tem um teste de rede rodando. Espere ele terminar.";
        _ = Safely(RunDnsTestAsync(), "testar os DNS");
        return "Certo, estou testando todos os DNS um por um. Leva um minutinho.";
    }

    private async Task RunDnsTestAsync()
    {
        await network!.TestAllDnsCommand.ExecuteAsync(null);
        var tested = network.DnsList.Where(d => d.Ms is not null).Take(6).ToList();
        if (tested.Count == 0)
        {
            Assistant?.Post(network.Message ?? "Nenhum DNS respondeu. Confira a conexão.");
            return;
        }

        var data = "DNS do mais rápido ao mais lento: " + string.Join("; ", tested.Select(d => $"{d.Name} {d.Result}" + (d.IsCurrent ? " (em uso agora)" : ""))) + ".";
        Assistant?.Post("Terminei o teste dos DNS:\n" + string.Join("\n", tested.Select((d, i) => $"{i + 1}. {d.Name}: {d.Result}" + (d.IsCurrent ? " (em uso)" : ""))));
        if (Assistant is not null)
            await Assistant.EvaluateAsync(data, "Recomende o DNS: diga qual é o mais rápido, se vale trocar do que está em uso e ofereça aplicar o mais rápido.");
    }

    private string StartDriverCheck()
    {
        if (drivers is null)
            return "A tela de Drivers não está disponível neste PC.";
        GoTo("Ferramentas", "Drivers");
        if (checkingDriver)
            return "Já estou verificando o driver. Espere um instante.";
        _ = Safely(CheckDriverOnceAsync(), "verificar o driver de vídeo");
        return "Certo, estou vendo o driver da sua placa de vídeo.";
    }

    private async Task CheckDriverOnceAsync()
    {
        checkingDriver = true;
        try { await CheckDriverAsync(); }
        finally { checkingDriver = false; }
    }

    private async Task CheckDriverAsync()
    {
        await drivers!.LoadAsync();
        if (drivers.Main is not { } main)
        {
            Assistant?.Post("Não achei uma placa de vídeo NVIDIA ou AMD para consultar. Use o site oficial do fabricante da placa.");
            return;
        }

        if (!main.CanCheck)
        {
            Assistant?.Post($"A {main.Name} não tem consulta automática. Use o site oficial do fabricante.");
            return;
        }

        await drivers.CheckCommand.ExecuteAsync(main);
        var data = $"Placa: {main.Name}. Driver instalado: {main.InstalledVersion}" + (main.InstalledDate is { } d ? $" de {d}" : "") + ". " +
                   (main.Latest is { } l ? $"Mais novo disponível: {l}. " : "") +
                   (main.UpdateAvailable ? "Há versão nova." : main.UpToDate ? "O driver está em dia." : main.Message ?? "Não consegui confirmar a versão mais nova.");
        Assistant?.Post("Terminei de ver o driver:\n" + data);
        if (Assistant is not null)
            await Assistant.EvaluateAsync(data, "Diga se vale atualizar o driver da placa de vídeo e por quê. Se houver versão nova, ofereça instalar o driver de vídeo.");
    }

    private async Task OpenBoardSupportAsync()
    {
        await drivers!.LoadAsync();
        if (drivers.SupportUrl is null)
        {
            Assistant?.Post("Não achei a página de suporte da sua placa-mãe. Procure pelo modelo dela no site do fabricante.");
            return;
        }

        drivers.OpenSupportCommand.Execute(null);
        Assistant?.Post($"Abri a página de suporte da {drivers.BoardText}. Lá ficam os drivers de Wi-Fi, Bluetooth e chipset, e os utilitários da marca.");
    }

    private string StartInstall(AfsBench.Core.Programs.Installable program)
    {
        if (ProgramInstaller is not { } installer)
            return "Não consigo instalar programas neste PC.";
        if (!installer.IsAvailable())
            return "Este Windows não tem o winget (o \"Instalador de Aplicativos\" da Microsoft). Instale ele pela Microsoft Store, ou baixe o " +
                program.Name + " direto do site oficial, e me peça de novo.";
        _ = Safely(InstallAsync(installer, program), "instalar o programa");
        return $"Certo, estou baixando e instalando o {program.Name}. Pode demorar alguns minutos, e o Windows pode pedir permissão. Eu aviso aqui quando terminar.";
    }

    private async Task InstallAsync(AfsBench.Core.Programs.IProgramInstaller installer, AfsBench.Core.Programs.Installable program)
    {
        AfsBench.Core.Programs.ProgramInstallResult result;
        installingPrograms++;
        try { result = await installer.InstallAsync(program.WingetId, CancellationToken.None); }
        finally { installingPrograms--; }
        Assistant?.Post(result switch
        {
            AfsBench.Core.Programs.ProgramInstallResult.Installed => $"Pronto, o {program.Name} foi instalado.",
            AfsBench.Core.Programs.ProgramInstallResult.AlreadyInstalled => $"O {program.Name} já estava instalado neste PC.",
            AfsBench.Core.Programs.ProgramInstallResult.WingetMissing => "O winget sumiu no meio do caminho. Nada foi instalado.",
            AfsBench.Core.Programs.ProgramInstallResult.Cancelled => $"A instalação do {program.Name} foi cancelada.",
            _ => $"Não consegui instalar o {program.Name}. Pode ter sido a conexão ou o Windows recusou. Tente de novo ou baixe do site oficial.",
        });
    }

    private string? GoTo(string areaTitle, string tabTitle)
    {
        if (Areas.FirstOrDefault(a => a.Title == areaTitle) is not { } area || area.Tabs.FirstOrDefault(t => t.Title == tabTitle) is not { } tab)
            return "Essa tela não está disponível neste PC.";
        SelectedArea = area;
        SelectedTab = tab;
        return null;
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

    /// <summary>Espera antes de apagar o aviso do relatório (trocado nos testes).</summary>
    public Func<TimeSpan, CancellationToken, Task> ReportDelay { get; init; } = Task.Delay;

    /// <summary>Tempo que o aviso do relatório fica na tela depois da última mensagem.</summary>
    public static readonly TimeSpan ReportTextTime = TimeSpan.FromSeconds(6);

    private CancellationTokenSource? reportClear;

    /// <summary>Mostra o aviso. Mensagem de andamento (stays) fica até a próxima; as outras somem depois de 6 s.</summary>
    private void ShowReportText(string text, bool stays)
    {
        reportClear?.Cancel();
        reportClear = null;
        ReportText = text;
        if (stays)
            return;
        var cts = reportClear = new CancellationTokenSource();
        _ = ClearReportTextLaterAsync(cts);
    }

    private async Task ClearReportTextLaterAsync(CancellationTokenSource cts)
    {
        try
        {
            await ReportDelay(ReportTextTime, cts.Token);
        }
        catch (OperationCanceledException)
        {
            cts.Dispose();
            return;
        }
        if (!cts.IsCancellationRequested && ReferenceEquals(reportClear, cts))
        {
            reportClear = null;
            ReportText = null;
        }
        // Quem substituiu esta fonte já a cancelou e tirou do campo; aqui ninguém mais a usa.
        if (!ReferenceEquals(reportClear, cts))
            cts.Dispose();
    }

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
        ShowReportText(Assistant is { Enabled: true } ? "Gerando o relatório com a análise da IA, leva alguns segundos..." : "Gerando o relatório...", stays: true);
        try
        {
            var file = await Task.Run(MakeReport);
            ShowReportText("Relatório salvo em Documentos > AfsBench > Relatórios. Abri a pasta e o relatório.", stays: false);
            RevealFile?.Invoke(file);
        }
        catch (Exception ex)
        {
            LogReportError?.Invoke(ex);
            ShowReportText(ex is IOException or UnauthorizedAccessException
                ? "Não foi possível salvar o relatório agora. Tente de novo."
                : "Não deu para gerar o relatório: " + ex.Message, stays: false);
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
        if (pawnIo is null || IsInstallingPawnIo)
            return;
        IsInstallingPawnIo = true;
        PawnIoText = "Instalando o PawnIO… siga a janela do instalador.";
        try
        {
            var result = await pawnIo.InstallAsync(CancellationToken.None);
            PawnIoJustInstalled = result == DriverInstallResult.Installed;
            PawnIoText = result switch
            {
                DriverInstallResult.Installed => "PawnIO instalado! Falta só reiniciar o AfsBench para ele ler a temperatura do processador e os sensores da placa-mãe.",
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
