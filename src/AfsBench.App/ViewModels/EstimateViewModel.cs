using System.Collections.ObjectModel;
using System.Globalization;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Overview;
using AfsBench.Core.Presentation;
using AfsBench.Core.Settings;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

/// <summary>Um jogo na tela de FPS esperado (a capa e a linha da tabela usam o mesmo).</summary>
/// <param name="Source">"medido (3 partidas, 1920x1080)", "simulado pelos seus jogos" ou "tabela".</param>
public sealed record EstimateRow(string Name, string Genre, string Fps, string Low, string Limiter, string Source, FpsSource Kind)
{
    /// <summary>FPS médio e 1% mais baixo em número (a barra e a ordem usam estes).</summary>
    public double AvgValue { get; init; }
    public double LowValue { get; init; }
    /// <summary>FPS que enche a barra toda na tabela.</summary>
    public double BarMax { get; init; } = 240;
    /// <summary>Capa ou ícone do jogo, quando a Biblioteca já tem.</summary>
    public GameArtImage? Art { get; init; }

    public bool IsMeasured => Kind == FpsSource.Medido;
    public bool IsSimulated => Kind == FpsSource.Simulado;
    public bool IsTable => Kind == FpsSource.Tabela;
    /// <summary>Jogo que o usuário adicionou à mão.</summary>
    public bool IsCustom { get; init; }
    public string SourceTag => Kind == FpsSource.Medido ? "medido" : IsCustom ? "seu jogo" : Kind == FpsSource.Simulado ? "simulado" : "tabela";

    // Faixas de cor do FPS: 144 ou mais, 75 ou mais, 60 ou mais e abaixo disso.
    public bool IsFast => AvgValue >= 144;
    public bool IsGood => AvgValue is >= 75 and < 144;
    public bool IsOk => AvgValue is >= 60 and < 75;
    public bool IsLow => AvgValue < 60;

    public bool IsGpuLimit => Limiter == "placa de vídeo";
    public bool IsCpuLimit => Limiter == "processador";

    /// <summary>"1% baixo 52, placa de vídeo limita" (a linha pequena da capa).</summary>
    public string Detail => $"1% baixo {Low}" + Limiter switch
    {
        "" or "-" => "",
        "placa de vídeo" or "processador" => $", {Limiter} limita",
        _ => $", {Limiter}",
    };

    public Avalonia.Media.IImage? Cover => Art is { IsCover: true } a ? a.Image : null;
    public Avalonia.Media.IImage? Icon => Art is { IsCover: false } a ? a.Image : null;
    public bool HasCover => Art is { IsCover: true };
    public bool HasIcon => Art is { IsCover: false };
    public bool NoArt => Art is null;
    /// <summary>Letra grande quando não tem imagem nenhuma.</summary>
    public string Initial => Name.FirstOrDefault(char.IsLetterOrDigit) is var c && c != default ? char.ToUpperInvariant(c).ToString() : "?";
}

/// <summary>Um jogo do usuário na lista do menu "Adicionar jogo", com o remover em dois passos (Remover e depois Confirmar).</summary>
public sealed partial class CustomGameItem(CustomEstimateGame game) : ObservableObject
{
    public CustomEstimateGame Game { get; } = game;
    public string Name => Game.Name;
    public string Detail => $"parecido com {Game.SimilarTo}, {EstimateViewModel.HeavinessText(Game.Heaviness)}";
    /// <summary>Esperando o "Confirmar" do remover.</summary>
    [ObservableProperty] public partial bool Confirming { get; set; }
}

/// <summary>
/// FPS esperado e gargalo teórico: quanto 32 jogos populares devem rodar com este processador e esta placa (ou com
/// outra combinação escolhida, para montar PC de teste), sem precisar jogar. É uma estimativa por tabela, não medição.
/// Mostra em capas (padrão) ou em tabela com barras.
/// </summary>
public sealed partial class EstimateViewModel : ObservableObject
{
    public const string ThisPc = "Este PC";
    public const string ViewCovers = "capas";
    public const string ViewTable = "tabela";
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly Func<HardwareInventory?> inventory;
    private readonly Func<IReadOnlyList<BenchmarkResult>> benchmarks;
    private readonly Func<IReadOnlyList<GameSessionRecord>> sessions;

    /// <summary>Partidas importadas de outros PCs (banco de FPS); montado no App.</summary>
    public Func<IReadOnlyList<GameSessionRecord>>? Database { get; init; }
    /// <summary>Exporta o banco (este PC + importados) e devolve o arquivo; montado no App.</summary>
    public Func<string?>? ExportDatabase { get; init; }
    /// <summary>Escolhe um .afsbench e soma ao banco; devolve quantas partidas entraram (null = cancelou ou arquivo ruim).</summary>
    public Func<Task<(int Added, string Name)?>>? ImportDatabase { get; init; }

    // ---- Estimar com IA (pesquisa na internet): só aparece com a IA ligada e o Google Gemini escolhido ----

    /// <summary>A IA (opcional). Montado no App; null = sem IA (testes).</summary>
    public AfsBench.Core.Ai.AiService? Ai { get; init; }

    /// <summary>A lupa da IA só existe quando a IA está ligada nos Ajustes e o provedor pesquisa na internet.</summary>
    public bool AiVisible => Ai?.CanSearchWeb == true;

    [ObservableProperty] public partial string AiGame { get; set; } = "";
    [ObservableProperty] public partial bool AiBusy { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasAiResult))] public partial string? AiResult { get; private set; }
    public bool HasAiResult => AiResult is not null;

    private string? lastCpuName, lastGpuName;

    /// <summary>Pesquisa na internet o FPS do jogo para as peças e a configuração escolhidas aqui. "Reanalisar" é o mesmo botão: refaz com a configuração de agora.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task AskAiAsync()
    {
        if (Ai is not { CanSearchWeb: true } ai || AiBusy)
            return;
        var game = AiGame.Trim();
        if (game.Length == 0)
        {
            AiResult = "Escreva o nome do jogo e clique na lupa.";
            return;
        }

        AiBusy = true;
        AiResult = "A IA está pesquisando na internet... pode levar uns segundos.";
        try
        {
            var ram = inventory()?.Memory.Sum(m => m.CapacityBytes) / (1024.0 * 1024 * 1024);
            var (est, error) = await ai.EstimateFpsAsync(game, lastCpuName, lastGpuName, ram > 0 ? ram : null, Resolution, Preset, Upscaling);
            AiResult = est?.Describe(game) ?? error;
        }
        finally
        {
            AiBusy = false;
        }
    }

    /// <summary>Imagem do jogo pelo nome (a da Biblioteca); montado no App. Null ou sem imagem = letra grande.</summary>
    public Func<string, GameArtImage?>? LoadArt { get; init; }

    /// <summary>
    /// Busca em segundo plano a capa de um jogo que ficou sem imagem (true = já dá para ler pelo <see cref="LoadArt"/>);
    /// montado no App. Quando chega, só aquele cartão troca a letra pela capa.
    /// </summary>
    public Func<string, Task<bool>>? FetchArt { get; init; }

    /// <summary>Layout da máquina (os Hz do monitor principal vêm daqui); montado no App.</summary>
    public Func<MachineLayout?>? Layout { get; init; }

    /// <summary>Jeito guardado nas configurações ("capas" ou "tabela"); só vale na criação da tela.</summary>
    public Func<string>? LoadView
    {
        init
        {
            if (value is not null)
                view = Normalize(value());
        }
    }

    /// <summary>Guarda o jeito escolhido nas configurações; montado no App.</summary>
    public Action<string>? SaveView { get; init; }

    /// <summary>Jogos adicionados pelo usuário guardados nas configurações; só vale na criação da tela.</summary>
    public Func<IReadOnlyList<CustomEstimateGame>>? LoadCustomGames
    {
        init
        {
            if (value is not null)
                foreach (var g in value())
                    if (g.Normalized() is { } ok)
                        CustomItems.Add(new CustomGameItem(ok));
        }
    }

    /// <summary>Guarda a lista dos jogos do usuário nas configurações; montado no App.</summary>
    public Action<IReadOnlyList<CustomEstimateGame>>? SaveCustomGames { get; init; }

    /// <summary>Os jogos do usuário (lista do menu "Adicionar jogo").</summary>
    public ObservableCollection<CustomGameItem> CustomItems { get; } = [];
    public bool HasCustom => CustomItems.Count > 0;

    /// <summary>Jogos do catálogo que servem de "parecido com".</summary>
    public IReadOnlyList<string> SimilarChoices { get; } = [.. FpsEstimator.Games.Select(g => g.Name)];

    [ObservableProperty] public partial string NewName { get; set; } = "";
    [ObservableProperty] public partial string NewSimilar { get; set; } = "Cyberpunk 2077";
    /// <summary>Peso do novo jogo: 0,6 (mais leve) a 1,6 (mais pesado); 1 = igual ao parecido.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NewHeavinessText))] public partial double NewHeaviness { get; set; } = 1.0;
    [ObservableProperty] public partial string? AddError { get; private set; }

    public string NewHeavinessText => HeavinessText(NewHeaviness);

    /// <summary>"igual", "mais leve (0,80x)" ou "mais pesado (1,30x)".</summary>
    public static string HeavinessText(double h) =>
        Math.Abs(h - 1) < 0.025 ? "igual (1,00x)" : $"{(h < 1 ? "mais leve" : "mais pesado")} ({h.ToString("0.00", PtBr)}x)";

    partial void OnNewNameChanged(string value) => AddError = null;

    /// <summary>Soma o jogo digitado à lista (guarda nas configurações e entra na tabela).</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void AddCustom()
    {
        var game = new CustomEstimateGame(NewName, NewSimilar, NewHeaviness).Normalized();
        if (game is null)
        {
            AddError = (NewName ?? "").Trim().Length == 0 ? "Escreva o nome do jogo." : "Escolha um jogo parecido.";
            return;
        }
        if (FpsEstimator.Games.Any(g => g.Name.Equals(game.Name, StringComparison.OrdinalIgnoreCase)))
        {
            AddError = "Esse jogo já está na lista.";
            return;
        }
        if (CustomItems.Any(i => i.Name.Equals(game.Name, StringComparison.OrdinalIgnoreCase)))
        {
            AddError = "Você já adicionou esse jogo.";
            return;
        }
        if (CustomItems.Count >= CustomEstimateGame.MaxCount)
        {
            AddError = $"No máximo {CustomEstimateGame.MaxCount} jogos seus.";
            return;
        }
        CustomItems.Add(new CustomGameItem(game));
        NewName = "";
        NewHeaviness = 1.0;
        CustomChanged();
    }

    /// <summary>Primeiro passo de remover: o botão vira "Confirmar" (os outros voltam ao normal).</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void AskRemoveCustom(CustomGameItem item)
    {
        foreach (var i in CustomItems)
            i.Confirming = i == item;
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void CancelRemoveCustom(CustomGameItem item) => item.Confirming = false;

    /// <summary>Segundo passo: tira o jogo da lista e das configurações.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ConfirmRemoveCustom(CustomGameItem item)
    {
        if (!item.Confirming || !CustomItems.Remove(item))
            return;
        CustomChanged();
    }

    private void CustomChanged()
    {
        OnPropertyChanged(nameof(HasCustom));
        SaveCustomGames?.Invoke([.. CustomItems.Select(i => i.Game)]);
        Refresh();
    }

    private string view = ViewCovers;
    private static string Normalize(string? v) => v == ViewTable ? ViewTable : ViewCovers;

    /// <summary>"capas" (padrão) ou "tabela". Trocar guarda a escolha.</summary>
    public string View
    {
        get => view;
        set
        {
            if (!SetProperty(ref view, Normalize(value)))
                return;
            OnPropertyChanged(nameof(IsCovers));
            OnPropertyChanged(nameof(IsTable));
            OnPropertyChanged(nameof(ViewLabel));
            SaveView?.Invoke(view);
        }
    }

    public bool IsCovers => view == ViewCovers;
    public bool IsTable => view == ViewTable;

    /// <summary>Os dois botões do alto: Capas e Tabela.</summary>
    public IReadOnlyList<string> ViewOptions { get; } = ["Capas", "Tabela"];

    /// <summary>O botão marcado (liga o ListBox das pílulas ao <see cref="View"/>).</summary>
    public string ViewLabel
    {
        get => IsTable ? "Tabela" : "Capas";
        set
        {
            if (value is not null)
                View = value == "Tabela" ? ViewTable : ViewCovers;
        }
    }

    /// <summary>Hz do monitor principal; null quando não houve leitura (a tabela não desenha o risco).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BarHeader))] public partial int? MonitorHz { get; private set; }

    /// <summary>Título da coluna da barra na tabela.</summary>
    public string BarHeader => MonitorHz is { } hz ? $"FPS médio (o risco é o {hz} Hz do seu monitor)" : "FPS médio";

    /// <summary>
    /// Lê de novo o monitor principal (o layout da máquina chega depois e muda com o tempo). O risco marca o máximo que
    /// o monitor aguenta; sem máximo, os Hz de agora.
    /// </summary>
    public void RefreshMonitor()
    {
        // A escala das barras depende dos Hz.
        if (ReadMonitor() && Rows.Count > 0)
            Refresh();
    }

    /// <summary>Lê o monitor principal; true quando os Hz mudaram.</summary>
    private bool ReadMonitor()
    {
        var main = HomeSummary.Monitors(inventory()?.Monitors ?? [], Layout?.Invoke()?.Monitors).FirstOrDefault();
        var hz = main is null ? null : main.MaxHz ?? main.NowHz;
        if (hz == MonitorHz)
            return false;
        MonitorHz = hz;
        return true;
    }

    /// <summary>Desenho do processador e da placa escolhidos.</summary>
    [ObservableProperty] public partial CpuArtSpec CpuSpec { get; private set; } = PartArtSpec.Cpu(null);
    [ObservableProperty] public partial GpuArtSpec GpuSpec { get; private set; } = PartArtSpec.Gpu(null, null);

    /// <summary>Procura pelo nome ou pelo tipo do jogo.</summary>
    [ObservableProperty] public partial string Search { get; set; } = "";
    partial void OnSearchChanged(string value) => ApplyFilter();

    /// <summary>O que as duas visões mostram: <see cref="Rows"/> menos o que a busca tirou.</summary>
    public ObservableCollection<EstimateRow> Shown { get; } = [];
    [ObservableProperty] public partial string CountText { get; private set; } = "";
    [ObservableProperty] public partial bool NoMatch { get; private set; }

    private void ApplyFilter()
    {
        var q = (Search ?? "").Trim();
        Shown.Clear();
        foreach (var r in Rows.Where(r => q.Length == 0 || r.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                                          || r.Genre.Contains(q, StringComparison.CurrentCultureIgnoreCase)))
            Shown.Add(r);
        NoMatch = Shown.Count == 0 && Rows.Count > 0;
        CountText = (Shown.Count == 1 ? "1 jogo" : $"{Shown.Count} jogos") + ", do que mais roda para o que menos roda";
    }

    [ObservableProperty] public partial string? DbMessage { get; private set; }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Export()
    {
        try { DbMessage = ExportDatabase?.Invoke() is { } file ? $"Banco salvo em {file}. Leve para o HD externo ou para o PC principal." : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { DbMessage = "Não deu para salvar: " + ex.Message; }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private async Task ImportAsync()
    {
        if (ImportDatabase is null)
            return;
        try
        {
            var r = await ImportDatabase();
            if (r is not { } ok)
                return;
            DbMessage = ok.Added == 0 ? $"{ok.Name}: nenhuma partida nova (já estavam no banco)." : $"{ok.Name}: {ok.Added} partida(s) somada(s) ao banco.";
            Refresh();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { DbMessage = "Não deu para importar: " + ex.Message; }
    }

    /// <summary>Fecha a mensagem do banco.</summary>
    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void DismissDbMessage() => DbMessage = null;

    public EstimateViewModel(Func<HardwareInventory?> inventory, Func<IReadOnlyList<BenchmarkResult>> benchmarks,
        Func<IReadOnlyList<GameSessionRecord>> sessions)
    {
        this.inventory = inventory;
        this.benchmarks = benchmarks;
        this.sessions = sessions;
        CpuChoices = [ThisPc, .. FpsEstimator.CpuTable.Select(c => c.Key)];
        GpuChoices = [ThisPc, .. FpsEstimator.GpuTable.Select(g => g.Key)];
    }

    public IReadOnlyList<string> CpuChoices { get; }
    public IReadOnlyList<string> GpuChoices { get; }
    public IReadOnlyList<string> Resolutions => FpsEstimator.Resolutions;
    public IReadOnlyList<string> Presets => FpsEstimator.Presets;
    public IReadOnlyList<string> Upscalings => FpsEstimator.Upscalings;
    public IReadOnlyList<string> Caps { get; } = [.. FpsEstimator.Caps.Select(c => c == 0 ? "Sem limite" : $"{c} FPS")];
    public ObservableCollection<EstimateRow> Rows { get; } = [];

    [ObservableProperty] public partial string SelectedCpu { get; set; } = ThisPc;
    [ObservableProperty] public partial string SelectedGpu { get; set; } = ThisPc;
    [ObservableProperty] public partial string Resolution { get; set; } = "1920x1080";
    [ObservableProperty] public partial string Preset { get; set; } = "Alto";
    [ObservableProperty] public partial string Upscaling { get; set; } = "Desligado";
    [ObservableProperty] public partial string Cap { get; set; } = "Sem limite";

    [ObservableProperty] public partial string CpuText { get; private set; } = "";
    [ObservableProperty] public partial string GpuText { get; private set; } = "";
    [ObservableProperty] public partial string BalanceText { get; private set; } = "";
    /// <summary>Quanto da régua fica antes e depois do marcador (as duas colunas da régua, em partes).</summary>
    [ObservableProperty] public partial GridLength BalanceBefore { get; private set; } = new(0.5, GridUnitType.Star);
    [ObservableProperty] public partial GridLength BalanceAfter { get; private set; } = new(0.5, GridUnitType.Star);

    partial void OnSelectedCpuChanged(string value) => Refresh();
    partial void OnSelectedGpuChanged(string value) => Refresh();
    partial void OnResolutionChanged(string value) => Refresh();
    partial void OnPresetChanged(string value) => Refresh();
    partial void OnUpscalingChanged(string value) => Refresh();
    partial void OnCapChanged(string value) => Refresh();

    public void Refresh()
    {
        ReadMonitor();
        var inv = inventory();
        var benches = benchmarks();
        double? Last(string id) => benches.Where(b => b.TestId == id && b.Score is not null).MaxBy(b => b.StartedAt)?.Score;

        var thisCpu = SelectedCpu == ThisPc;
        var thisGpu = SelectedGpu == ThisPc;
        var cpuName = thisCpu ? inv?.Cpus.FirstOrDefault()?.Name : SelectedCpu;
        var thisGpuInfo = inv?.Gpus.OrderByDescending(g => g.VramBytes ?? 0).FirstOrDefault();
        var gpuName = thisGpu ? thisGpuInfo?.Name : SelectedGpu;
        lastCpuName = cpuName;
        lastGpuName = gpuName;
        OnPropertyChanged(nameof(AiVisible));
        var cpu = FpsEstimator.CpuIndex(cpuName, thisCpu ? Last(BenchmarkCatalog.CpuGame.Id) : null);
        var gpu = FpsEstimator.GpuIndex(gpuName, thisGpu ? Last(BenchmarkCatalog.GpuScene.Id) : null);
        CpuText = $"{cpuName ?? "processador ainda não lido"} · índice {cpu.Value.ToString("0", PtBr)} ({cpu.Source})";
        GpuText = $"{(gpuName is null ? "placa ainda não lida" : FpsEstimator.ShortGpuName(gpuName))} · índice {gpu.Value.ToString("0", PtBr)} ({gpu.Source})";
        // Placa escolhida na lista não tem memória lida: o desenho completo (não a integrada).
        CpuSpec = PartArtSpec.Cpu(cpuName);
        GpuSpec = PartArtSpec.Gpu(gpuName, thisGpu ? thisGpuInfo?.VramBytes : 8L << 30);

        var (ratio, text) = FpsEstimator.Balance(gpu.Value, cpu.Value);
        BalanceText = text;
        var pos = FpsEstimator.BalancePosition(ratio);
        BalanceBefore = new GridLength(pos, GridUnitType.Star);
        BalanceAfter = new GridLength(1 - pos, GridUnitType.Star);

        // Banco local: as partidas medidas neste PC. Os jogados mostram o medido; os outros, a tabela corrigida pelo
        // fator do PC (medido ÷ previsto nos jogos sem trava).
        // Deste PC: as partidas daqui (quando as peças são as deste PC) e as do banco com o mesmo processador e placa.
        var fromDb = (Database?.Invoke() ?? []).Where(s => FpsEstimator.SamePart(s.Cpu, cpuName, FpsEstimator.CpuKey)
                                                          && FpsEstimator.SamePart(s.Gpu, gpuName, FpsEstimator.GpuKey));
        var pool = (thisCpu && thisGpu ? sessions() : []).Concat(fromDb).DistinctBy(s => s.Id).ToList();
        var measured = FpsCalibration.Measure(pool);
        var factor = FpsCalibration.Factor(measured, gpu.Value, cpu.Value);
        FactorText = factor is { } f
            ? $"Fator do seu PC: {f.Value.ToString("0.00", PtBr)}x (a partir de {f.Games} jogo(s) que você jogou sem trava de FPS). Os jogos que você ainda não jogou usam a tabela corrigida por esse fator."
            : thisCpu && thisGpu
                ? "Jogue com o AfsBench aberto (sem limite de FPS) para ele aprender o seu PC: cada jogo medido corrige a estimativa dos outros."
                : "Nenhuma partida com essas peças no banco ainda: só a tabela. Importe os resultados do PC de teste para ele aprender.";

        var cap = int.TryParse(Cap.Split(' ')[0], out var c) ? c : 0;
        var rows = new List<EstimateRow>();
        var custom = FpsEstimator.CustomGames(CustomItems.Select(i => i.Game));
        foreach (var g in FpsEstimator.Games.Concat(custom))
        {
            var e = FpsEstimator.Estimate(g, gpu.Value, cpu.Value, Resolution, Preset, Upscaling);
            var limiter = Limiter(e.Limiter);
            var m = measured.FirstOrDefault(x => g.Custom ? x.Game.Equals(g.Name, StringComparison.OrdinalIgnoreCase) : FpsEstimator.Find(x.Game) == g);
            if (m is not null)
            {
                rows.Add(Row(g.Name, GenreText(g), m.Average, m.OnePercentLow, m.Capped ? "trava de FPS" : limiter,
                    $"medido ({m.Sessions} partida(s), {m.Width}x{m.Height})", FpsSource.Medido, g.Custom));
                continue;
            }
            double avg = e.Avg, low = e.Low1;
            var source = FpsSource.Tabela;
            if (factor is { } k && e.Limiter != FpsLimiter.Engine)
            {
                (avg, low, source) = (avg * k.Value, low * k.Value, FpsSource.Simulado);
            }
            if (cap > 0 && avg > cap)
            {
                (avg, low, limiter) = (cap, Math.Min(low, cap), "seu limite");
            }
            rows.Add(Row(g.Name, GenreText(g), avg, low, limiter,
                g.Custom ? $"seu jogo: {CustomItems.FirstOrDefault(i => i.Name == g.Name)?.Detail}"
                : source == FpsSource.Simulado ? "simulado pelos seus jogos"
                : g.EstimateBasis is not null ? g.EstimateBasis + ", sem requisitos oficiais" : g.Estimated ? "estimado, sem requisitos oficiais" : "tabela", source, g.Custom));
        }
        // Jogos medidos que não estão na tabela também entram: é resultado real.
        foreach (var m in measured.Where(x => FpsEstimator.Find(x.Game) is null && !custom.Any(c => c.Name.Equals(x.Game, StringComparison.OrdinalIgnoreCase))).OrderBy(x => x.Game, StringComparer.CurrentCultureIgnoreCase))
            rows.Add(Row(m.Game, "jogado por você", m.Average, m.OnePercentLow, m.Capped ? "trava de FPS" : "-",
                $"medido ({m.Sessions} partida(s), {m.Width}x{m.Height})", FpsSource.Medido));

        // Do que mais roda para o que menos roda. A escala da barra vai até o jogo mais rápido (no máximo 480, para um
        // jogo leve com 1000 FPS não deixar os outros minúsculos) e sempre cabe o risco dos Hz.
        rows = [.. rows.OrderByDescending(r => r.AvgValue)];
        var reference = rows.Count == 0 ? 0 : rows[0].AvgValue;
        var barMax = Math.Clamp(Math.Ceiling(Math.Max(reference, (MonitorHz ?? 0) * 1.5) / 60) * 60, 180, 480);
        Rows.Clear();
        foreach (var r in rows)
            Rows.Add(r with { BarMax = barMax });
        ApplyFilter();
        FetchMissingArt();
    }

    /// <summary>Tipo do jogo e o ano de lançamento ("RPG · 2026"); sem requisitos oficiais do PC, avisa que é estimado.</summary>
    private static string GenreText(CatalogGame g) =>
        (g.Year > 0 ? $"{g.Genre} · {g.Year}" : g.Genre) + (g.EstimateBasis is not null ? " · " + g.EstimateBasis : g.Estimated ? " · estimado" : "");

    private EstimateRow Row(string name, string genre, double avg, double low, string limiter, string source, FpsSource kind, bool custom = false) =>
        new(name, genre, Whole(avg), Whole(low), limiter, source, kind)
        {
            IsCustom = custom,
            AvgValue = Math.Round(avg),
            LowValue = Math.Round(low),
            Art = SafeArt(name),
        };

    private GameArtImage? SafeArt(string name)
    {
        try { return LoadArt?.Invoke(name); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException) { return null; }
    }

    /// <summary>
    /// Relê as imagens dos jogos (a Biblioteca termina de carregar depois que a aba pode já ter sido aberta). Só troca a
    /// imagem: busca, ordem e números ficam como estão.
    /// </summary>
    public void RefreshArt()
    {
        if (Rows.Count == 0)
            return;
        for (var i = 0; i < Rows.Count; i++)
            Rows[i] = Rows[i] with { Art = SafeArt(Rows[i].Name) };
        ApplyFilter();
        FetchMissingArt();
    }

    private readonly HashSet<string> fetching = new(StringComparer.OrdinalIgnoreCase);
    // Jogos cuja capa falhou (nome -> hora em ms): ficam 2 minutos sem nova tentativa.
    private readonly Dictionary<string, long> failedArt = new(StringComparer.OrdinalIgnoreCase);
    internal const long FailedArtRetryMs = 120_000;

    /// <summary>Pede a capa dos jogos que estão só com a letra (um pedido por jogo de cada vez, sem travar a tela).</summary>
    private void FetchMissingArt()
    {
        if (FetchArt is null)
            return;
        var now = Environment.TickCount64;
        foreach (var name in Rows.Where(r => r.NoArt).Select(r => r.Name).ToList())
        {
            // Falhou há pouco (sem internet, por exemplo): não tenta de novo a cada filtro.
            if (failedArt.TryGetValue(name, out var failedAt) && now - failedAt < FailedArtRetryMs)
                continue;
            if (fetching.Add(name))
                _ = FetchArtAsync(name);
        }
    }

    private async Task FetchArtAsync(string name)
    {
        bool ok;
        try { ok = await FetchArt!(name); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or HttpRequestException or OperationCanceledException) { ok = false; }
        finally { fetching.Remove(name); }
        if (ok)
        {
            failedArt.Remove(name);
            ShowArt(name);
        }
        else
            failedArt[name] = Environment.TickCount64;
    }

    /// <summary>Troca a letra pela capa só no cartão do jogo (busca, ordem e rolagem ficam como estão).</summary>
    private void ShowArt(string name)
    {
        var art = SafeArt(name);
        if (art is null)
            return;
        for (var i = 0; i < Rows.Count; i++)
        {
            var old = Rows[i];
            if (!old.NoArt || !string.Equals(old.Name, name, StringComparison.OrdinalIgnoreCase))
                continue;
            var row = old with { Art = art };
            Rows[i] = row;
            var j = Shown.IndexOf(old);
            if (j >= 0)
                Shown[j] = row;
        }
    }

    [ObservableProperty] public partial string FactorText { get; private set; } = "";

    private static string Whole(double v) => Math.Round(v).ToString("0", PtBr);

    private static string Limiter(FpsLimiter l) => l switch
    {
        FpsLimiter.Gpu => "placa de vídeo",
        FpsLimiter.Cpu => "processador",
        FpsLimiter.UserCap => "seu limite",
        _ => "trava do jogo",
    };
}
