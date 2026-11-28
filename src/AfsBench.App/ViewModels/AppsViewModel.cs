using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using AfsBench.Core.Hardware;
using AfsBench.Windows.Apps;
using AfsBench.Windows.Games;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

/// <summary>Letra inicial e cor do programa que não tem ícone guardado.</summary>
internal static class AppTile
{
    // Cores fortes o bastante para a letra branca ficar legível, nos dois temas.
    private static readonly string[] Palette = ["#5865F2", "#E8590C", "#0E9AA7", "#2F9E44", "#8E5BE8", "#C2410C", "#D6336C"];

    public static string Initial(string name) => name.FirstOrDefault(char.IsLetterOrDigit) is var c and not '\0' ? char.ToUpperInvariant(c).ToString() : "?";

    public static IBrush Brand(string name)
    {
        var sum = 0;
        foreach (var c in name)
            sum += c;
        return new SolidColorBrush(Color.Parse(Palette[sum % Palette.Length]));
    }
}

/// <summary>Os ícones guardados dentro do AfsBench (Assets/AppIcons, Simple Icons CC0). Nada é baixado.</summary>
internal static class AppIcons
{
    private static readonly Dictionary<string, IImage?> Cache = [];

    public static IImage? Load(string? key)
    {
        if (string.IsNullOrEmpty(key) || !key.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            return null;
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var found))
                return found;
            try
            {
                using var stream = AssetLoader.Open(new Uri($"avares://AfsBench/Assets/AppIcons/{key}.png"));
                return Cache[key] = new Bitmap(stream);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException)
            {
                return Cache[key] = null;
            }
        }
    }

    /// <summary>Pixels BGRA do ícone do .exe viram uma imagem da tela.</summary>
    public static WriteableBitmap FromPixels(IconPixels px)
    {
        var bmp = new WriteableBitmap(new PixelSize(px.Width, px.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var fb = bmp.Lock();
        for (var y = 0; y < px.Height; y++)
            System.Runtime.InteropServices.Marshal.Copy(px.Bgra, y * px.Width * 4, fb.Address + y * fb.RowBytes, px.Width * 4);
        return bmp;
    }
}

public sealed partial class CatalogRow(CatalogApp app, bool installed) : ObservableObject
{
    public CatalogApp App { get; } = app;
    public string Name => App.Name;
    public string Description => App.Description;
    public string Category => App.Category;
    public string Initial { get; } = AppTile.Initial(app.Name);
    public IBrush Brand { get; } = AppTile.Brand(app.Name);
    /// <summary>O ícone: o do .exe do programa instalado e, se não, o guardado no AfsBench. Sem nenhum, vale a letra inicial.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasIcon))] public partial IImage? Icon { get; set; }
    public bool HasIcon => Icon is not null;
    [ObservableProperty] public partial bool Installed { get; set; } = installed;
    [ObservableProperty] public partial bool IsChecked { get; set; } = !installed && app.PreSelect;
    /// <summary>Resultado da última instalação deste programa (vazio antes de instalar).</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasStatus))] public partial string Status { get; set; } = "";
    public bool HasStatus => Status.Length > 0;
}

/// <summary>Um item de uma coluna da lista: o título de uma categoria ou um programa.</summary>
public sealed record ColumnEntry(string? Title, CatalogRow? Row)
{
    public bool IsHeader => Title is not null;
    public bool IsRow => Row is not null;
}

/// <summary>Uma coluna da lista de programas.</summary>
public sealed record AppColumn(IReadOnlyList<ColumnEntry> Entries);

/// <summary>Um resultado da busca no winget, com o botão de instalar.</summary>
public sealed partial class SearchRow(WingetPackage package) : ObservableObject
{
    public WingetPackage Package { get; } = package;
    public string Name => Package.Name;
    public string Details => $"{Package.Id} · {Package.Version}";
    public string Initial { get; } = AppTile.Initial(package.Name);
    public IBrush Brand { get; } = AppTile.Brand(package.Name);
    [ObservableProperty] public partial string Status { get; set; } = "";
}

public sealed partial class UpdateRow : ObservableObject
{
    private readonly CatalogRow? match;

    public UpdateRow(AppUpdate update, CatalogRow? match = null)
    {
        Update = update;
        this.match = match;
        Initial = AppTile.Initial(update.Name);
        Brand = AppTile.Brand(update.Name);
        if (match is not null)
            match.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(CatalogRow.Icon))
                {
                    OnPropertyChanged(nameof(Icon));
                    OnPropertyChanged(nameof(HasIcon));
                }
            };
    }

    public AppUpdate Update { get; }
    public string Name => Update.Name;
    public string Current => Update.Version;
    public string Available => Update.Available;
    public string Versions => $"{Update.Version} para {Update.Available}";
    public string Initial { get; }
    public IBrush Brand { get; }
    /// <summary>O mesmo ícone do programa na lista de instalar (quando ele está no catálogo).</summary>
    public IImage? Icon => match?.Icon;
    public bool HasIcon => Icon is not null;
    [ObservableProperty] public partial string Status { get; set; } = "";
}

/// <summary>
/// Tudo que a aba Programas pede ao sistema (winget, registro, ícones dos .exe), junto num lugar só para os testes
/// trocarem por falsos: no teste o winget nunca roda de verdade.
/// </summary>
public sealed record AppsBackend(
    bool Available,
    IReadOnlySet<string> InstalledNames,
    Func<IReadOnlyDictionary<string, string>> IconFiles,
    Func<string, IconPixels?> ExeIcon,
    Func<CancellationToken, Task<IReadOnlyList<AppUpdate>>> Updates,
    Func<string, CancellationToken, Task<IReadOnlyList<WingetPackage>>> Search,
    Func<string, bool, CancellationToken, Task<(bool Ok, string Message)>> Install)
{
    /// <summary>O de verdade: winget, registro e o ícone do .exe pelo Windows.</summary>
    public static AppsBackend Real()
    {
        var ok = Winget.Available;
        return new AppsBackend(ok, ok ? Winget.InstalledNames() : [], () => ok ? Winget.InstalledIconFiles() : new Dictionary<string, string>(),
            path => GameArt.Icon(path, 64), Winget.UpdatesAsync, Winget.SearchAsync, (id, upgrade, ct) => Winget.InstallAsync(id, ct, upgrade));
    }
}

/// <summary>
/// Aba Programas: instalar os essenciais depois de formatar (lista por categoria, com ícones), ver e aplicar atualizações
/// (winget) e o driver de vídeo. Tudo um programa por vez, mostrando o resultado de cada um.
/// </summary>
public sealed partial class AppsViewModel : ObservableObject
{
    /// <summary>Colunas da lista de programas.</summary>
    public const int ColumnCount = 5;

    private const double RowHeight = 38, HeaderHeight = 28;

    private readonly Func<HardwareInventory?> inventory;
    private readonly AppsBackend backend;
    private CancellationTokenSource? cts;

    public AppsViewModel(Func<HardwareInventory?> inventory, AppsBackend? backend = null)
    {
        this.inventory = inventory;
        this.backend = backend ?? AppsBackend.Real();
        WingetOk = this.backend.Available;
        Catalog = [.. Winget.Catalog.Select(a => new CatalogRow(a, Winget.IsInstalled(a, this.backend.InstalledNames)))];
        foreach (var row in Catalog)
        {
            row.Icon = AppIcons.Load(row.App.IconKey);
            row.PropertyChanged += OnRowChanged;
        }
        Updates.CollectionChanged += OnUpdatesChanged;
        RefreshUpToDate();
        Filter();
        LoadInstalledIcons();
    }

    public IReadOnlyList<CatalogRow> Catalog { get; }
    /// <summary>A lista em colunas (títulos das categorias e programas), já filtrada pelo texto de busca.</summary>
    public ObservableCollection<AppColumn> Columns { get; } = [];
    public ObservableCollection<SearchRow> SearchResults { get; } = [];
    public ObservableCollection<UpdateRow> Updates { get; } = [];
    public bool WingetOk { get; }

    /// <summary>"instalar" ou "atualizar".</summary>
    [ObservableProperty] public partial string Tab { get; set; } = "instalar";

    partial void OnTabChanged(string value)
    {
        OnPropertyChanged(nameof(TabIndex));
        OnPropertyChanged(nameof(IsInstallTab));
        OnPropertyChanged(nameof(IsUpdateTab));
        OnPropertyChanged(nameof(ShowColumns));
        OnPropertyChanged(nameof(ShowResults));
        OnPropertyChanged(nameof(Hint));
    }

    /// <summary>0 = Instalar, 1 = Atualizar (para as pílulas da tela).</summary>
    public int TabIndex
    {
        get => Tab == "atualizar" ? 1 : 0;
        set => Tab = value == 1 ? "atualizar" : "instalar";
    }

    public bool IsInstallTab => Tab != "atualizar";
    public bool IsUpdateTab => Tab == "atualizar";

    /// <summary>Quantos programas têm versão nova (do último "Buscar atualizações").</summary>
    public int UpdatesCount => Updates.Count;
    public bool HasUpdates => Updates.Count > 0;
    public bool NoUpdates => Updates.Count == 0;

    /// <summary>Filtra a lista e é o que BUSCAR NO WINGET procura.</summary>
    [ObservableProperty] public partial string Search { get; set; } = "";

    partial void OnSearchChanged(string value) => Filter();

    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Hint))] public partial string? Message { get; private set; }

    /// <summary>A resposta da última ação; sem ela, a dica da aba.</summary>
    public string Hint => Message ?? (IsUpdateTab ? "Atualizar um programa por vez, sem janelas." : "Marque e instale de uma vez, um por vez, sem janelas. O winget baixa do site do fabricante.");

    /// <summary>Quantos programas marcados ainda faltam instalar.</summary>
    public int SelectedCount => Catalog.Count(r => r.IsChecked && !r.Installed);
    public string InstallText => SelectedCount switch { 0 => "Instalar marcados", 1 => "Instalar 1 marcado", var n => $"Instalar {n} marcados" };

    /// <summary>Programas do catálogo que estão no PC e não têm versão nova na lista (o que o winget disse na última busca).</summary>
    public ObservableCollection<CatalogRow> UpToDate { get; } = [];
    public bool HasUpToDate => UpToDate.Count > 0;
    /// <summary>Se já houve "Buscar atualizações": antes disso não se sabe se estão em dia.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(UpToDateTitle))] public partial bool Searched { get; private set; }
    public string UpToDateTitle => Searched
        ? $"Em dia ({UpToDate.Count})"
        : $"Instalados do catálogo ({UpToDate.Count}): busque para ver se têm versão nova";

    private void RefreshUpToDate()
    {
        var pending = Updates.Select(u => u.Update.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        UpToDate.Clear();
        foreach (var r in Catalog.Where(r => r.Installed && !pending.Contains(r.App.WingetId)))
            UpToDate.Add(r);
        OnPropertyChanged(nameof(HasUpToDate));
        OnPropertyChanged(nameof(UpToDateTitle));
    }

    public bool HasSearchResults => SearchResults.Count > 0;
    /// <summary>Na aba Instalar, as colunas aparecem quando não há achados da busca no winget (que ocupam o lugar delas).</summary>
    public bool ShowColumns => IsInstallTab && !HasSearchResults;
    public bool ShowResults => IsInstallTab && HasSearchResults;

    public string DriverText => inventory()?.Gpus.FirstOrDefault() is { } g
        ? $"{g.Name}: driver {g.DriverVersion ?? "?"}" + (g.DriverDate is { } d ? $", de {d:dd/MM/yyyy}" : "")
        : "Placa de vídeo ainda não lida.";

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CatalogRow.IsChecked) or nameof(CatalogRow.Installed))
        {
            OnPropertyChanged(nameof(SelectedCount));
            OnPropertyChanged(nameof(InstallText));
        }
        if (e.PropertyName is nameof(CatalogRow.Installed))
            RefreshUpToDate();
    }

    private void OnUpdatesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(UpdatesCount));
        OnPropertyChanged(nameof(HasUpdates));
        OnPropertyChanged(nameof(NoUpdates));
        RefreshUpToDate();
    }

    /// <summary>
    /// Programa já instalado mostra o ícone do próprio .exe (o que o Windows usa), que vale mais que o guardado.
    /// Lê em segundo plano, para a tela abrir sem esperar. Sem argumento, vale para todos os instalados.
    /// </summary>
    private void LoadInstalledIcons(IEnumerable<CatalogRow>? only = null)
    {
        var rows = (only ?? Catalog.Where(r => r.Installed)).ToList();
        if (rows.Count == 0)
            return;
        _ = Task.Run(() =>
        {
            IReadOnlyDictionary<string, string> files;
            try { files = backend.IconFiles(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { return; }
            foreach (var row in rows)
            {
                if (IconFileFor(row.App, files) is not { } file)
                    continue;
                IconPixels? px;
                try { px = backend.ExeIcon(file); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { px = null; }
                if (px is not null)
                    Dispatcher.UIThread.Post(() => row.Icon = AppIcons.FromPixels(px));
            }
        });
    }

    private static string? IconFileFor(CatalogApp app, IReadOnlyDictionary<string, string> files)
    {
        foreach (var prefix in app.DisplayPrefix.Split('|'))
            foreach (var (name, file) in files)
                if (prefix.StartsWith('=') ? name.Equals(prefix[1..], StringComparison.OrdinalIgnoreCase) : name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return file;
        return null;
    }

    /// <summary>
    /// Monta as cinco colunas. Cada categoria fica inteira numa coluna sempre que dá; só as grandes (Dev) se dividem, e aí o
    /// título se repete na coluna seguinte ("Dev (cont.)"). Procura a menor altura de coluna que cabe em cinco.
    /// </summary>
    private void Filter()
    {
        var q = Search.Trim();
        var groups = Catalog
            .Where(r => q.Length == 0 || r.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                        || r.Description.Contains(q, StringComparison.CurrentCultureIgnoreCase) || r.Category.Contains(q, StringComparison.CurrentCultureIgnoreCase))
            .GroupBy(r => r.Category).Select(g => (Title: g.Key, Rows: g.ToList())).ToList();
        var low = (int)Math.Max(RowHeight + HeaderHeight, groups.Sum(g => HeaderHeight + g.Rows.Count * RowHeight) / ColumnCount);
        // Prova várias alturas de coluna nos dois jeitos (categoria inteira ou dividida com o título repetido) e fica com a lista
        // de colunas mais parecidas: a menor diferença entre a mais alta e a mais baixa. Em empate, categoria inteira.
        var (inteiras, difInteiras) = MaisParecida(groups, low, false);
        var (divididas, difDivididas) = MaisParecida(groups, low, true);
        var equilibradas = LayoutEquilibrado(groups);
        var difEquilibradas = equilibradas is null ? double.MaxValue : Diferenca(equilibradas);
        var best = inteiras is not null && difInteiras <= difDivididas && difInteiras <= difEquilibradas ? inteiras
            : equilibradas is not null && difEquilibradas <= difDivididas ? equilibradas : divididas ?? inteiras ?? [];
        while (best.Count < ColumnCount)
            best.Add([]);
        Columns.Clear();
        foreach (var c in best)
            Columns.Add(new AppColumn(c));
    }

    /// <summary>Das alturas de coluna provadas, a lista com a menor diferença entre a coluna mais alta e a mais baixa (com folga para a altura da tela).</summary>
    private static (List<List<ColumnEntry>>? Colunas, double Diferenca) MaisParecida(List<(string Title, List<CatalogRow> Rows)> groups, int low, bool splitSmall)
    {
        List<List<ColumnEntry>>? best = null;
        var bestDiff = double.MaxValue;
        for (var t = low; t <= low + 300; t++)
        {
            if (Layout(groups, t, splitSmall) is not { } cols)
                continue;
            var heights = cols.Select(c => c.Sum(e => e.IsHeader ? HeaderHeight : RowHeight)).ToList();
            // Coluna mais alta que o espaço da tela (uns 670) só vale se não houver outro jeito.
            var diff = heights.Max() - heights.Min() + (heights.Max() > 670 ? 1000 : 0);
            if (diff < bestDiff)
                (best, bestDiff) = (cols, diff);
        }
        return (best, bestDiff);
    }

    private static double Diferenca(List<List<ColumnEntry>> cols)
    {
        var heights = cols.Select(c => c.Sum(e => e.IsHeader ? HeaderHeight : RowHeight)).ToList();
        return heights.Max() - heights.Min() + (heights.Max() > 670 ? 1000 : 0);
    }

    /// <summary>
    /// Divide em qualquer linha, com o título repetido: cada coluna recebe uma parte igual do que ainda falta (então a
    /// última não sobra curta). Devolve null se precisar de mais de cinco colunas.
    /// </summary>
    private static List<List<ColumnEntry>>? LayoutEquilibrado(List<(string Title, List<CatalogRow> Rows)> groups)
    {
        var remaining = groups.Sum(g => HeaderHeight + g.Rows.Count * RowHeight);
        var cols = new List<List<ColumnEntry>> { new() };
        var limit = remaining / ColumnCount;
        double used = 0;
        foreach (var (title, rows) in groups)
        {
            var headerHere = false;
            var first = true;
            foreach (var row in rows)
            {
                var cost = RowHeight + (headerHere ? 0 : HeaderHeight);
                if (cols[^1].Count > 0 && used + cost - RowHeight / 2 > limit)
                {
                    if (cols.Count >= ColumnCount)
                        return null;
                    cols.Add([]);
                    used = 0;
                    headerHere = false;
                    limit = (remaining + (first ? 0 : HeaderHeight)) / (ColumnCount - cols.Count + 1);
                    cost = RowHeight + HeaderHeight;
                }
                if (!headerHere)
                {
                    cols[^1].Add(new ColumnEntry(first ? title : title + " (cont.)", null));
                    headerHere = true;
                    first = false;
                    used += HeaderHeight;
                }
                cols[^1].Add(new ColumnEntry(null, row));
                used += RowHeight;
                remaining -= RowHeight;
            }
            remaining -= HeaderHeight;
        }
        return cols;
    }

    /// <summary>Guloso: enche cada coluna até a altura dada. Devolve null se precisar de mais de cinco colunas.</summary>
    private static List<List<ColumnEntry>>? Layout(List<(string Title, List<CatalogRow> Rows)> groups, double limit, bool splitSmall)
    {
        var cols = new List<List<ColumnEntry>> { new() };
        double used = 0;
        bool Next()
        {
            if (cols.Count >= ColumnCount)
                return false;
            cols.Add([]);
            used = 0;
            return true;
        }
        foreach (var (title, rows) in groups)
        {
            var need = HeaderHeight + rows.Count * RowHeight;
            if (used > 0 && used + need > limit && need <= limit && !splitSmall && !Next())
                return null;
            var index = 0;
            var first = true;
            while (index < rows.Count)
            {
                var room = (int)((limit - used - HeaderHeight) / RowHeight);
                // Ao dividir, nunca deixa um título com um programa só no fim da coluna.
                if (room < Math.Min(2, rows.Count - index) && used > 0)
                {
                    if (!Next())
                        return null;
                    continue;
                }
                var take = Math.Min(room, rows.Count - index);
                if (take < 1)
                    return null;
                cols[^1].Add(new ColumnEntry(first ? title : title + " (cont.)", null));
                cols[^1].AddRange(rows.Skip(index).Take(take).Select(r => new ColumnEntry(null, r)));
                used += HeaderHeight + take * RowHeight;
                index += take;
                first = false;
                if (index < rows.Count && !Next())
                    return null;
            }
        }
        return cols;
    }

    [RelayCommand]
    private async Task SearchWingetAsync()
    {
        if (Search.Trim().Length < 2)
        {
            Message = "Escreva pelo menos 2 letras do programa para buscar no winget.";
            return;
        }
        if (!Begin())
            return;
        Message = $"Procurando \"{Search.Trim()}\" no winget...";
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var list = await backend.Search(Search, cts!.Token);
                SearchResults.Clear();
                foreach (var p in list.Take(30))
                    SearchResults.Add(new SearchRow(p));
                NotifyResults();
                Message = list.Count == 0 ? "O winget não achou nada com esse nome." : $"{list.Count} {(list.Count == 1 ? "resultado" : "resultados")} no winget" + (list.Count > 30 ? " (mostrando 30)." : ".");
            }
            catch (OperationCanceledException) { Message = "Parado."; }
            finally { End(); }
        }, m => Message = m, "buscar no winget");
    }

    /// <summary>Fecha os resultados do winget e volta para a lista de programas.</summary>
    [RelayCommand]
    private void CloseSearchResults()
    {
        SearchResults.Clear();
        NotifyResults();
    }

    private void NotifyResults()
    {
        OnPropertyChanged(nameof(HasSearchResults));
        OnPropertyChanged(nameof(ShowColumns));
        OnPropertyChanged(nameof(ShowResults));
    }

    [RelayCommand]
    private async Task InstallFoundAsync(SearchRow row)
    {
        if (!Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                row.Status = "instalando...";
                row.Status = (await backend.Install(row.Package.Id, false, cts!.Token)).Message;
            }
            catch (OperationCanceledException) { row.Status = "parado"; }
            finally { End(); }
        }, m => Message = m, "instalar o programa");
    }

    [RelayCommand]
    private async Task InstallSelectedAsync()
    {
        if (!Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                foreach (var row in Catalog.Where(r => r.IsChecked && !r.Installed).ToList())
                {
                    row.Status = "instalando...";
                    var (ok, text) = await backend.Install(row.App.WingetId, false, cts!.Token);
                    row.Status = text;
                    if (ok)
                    {
                        row.Installed = true;
                        row.IsChecked = false;
                        LoadInstalledIcons([row]);
                    }
                }
                Message = "Pronto. Veja o resultado ao lado de cada programa.";
            }
            catch (OperationCanceledException)
            {
                Message = "Parado.";
                foreach (var r in Catalog.Where(r => r.Status == "instalando..."))
                    r.Status = "parado";
            }
            finally { End(); }
        }, m => Message = m, "instalar os programas");
    }

    [RelayCommand]
    private async Task FindUpdatesAsync()
    {
        if (!Begin())
            return;
        Message = "Perguntando ao winget o que tem versão nova (leva alguns segundos)...";
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                var list = await backend.Updates(cts!.Token);
                Updates.Clear();
                Searched = true;
                foreach (var u in list)
                    Updates.Add(new UpdateRow(u, Catalog.FirstOrDefault(r => r.App.WingetId.Equals(u.Id, StringComparison.OrdinalIgnoreCase))));
                Message = list.Count == 0 ? "Tudo atualizado (entre os programas que o winget conhece)." : $"{list.Count} {(list.Count == 1 ? "programa com versão nova" : "programas com versão nova")}.";
            }
            catch (OperationCanceledException) { Message = "Parado."; }
            finally { End(); }
        }, m => Message = m, "buscar atualizações");
    }

    [RelayCommand]
    private Task UpdateOneAsync(UpdateRow row) => UpdateRows([row]);

    [RelayCommand]
    private Task UpdateAllAsync() => UpdateRows([.. Updates]);

    private async Task UpdateRows(IReadOnlyList<UpdateRow> rows)
    {
        if (!Begin())
            return;
        await ScreenOperation.RunAsync(async () =>
        {
            try
            {
                foreach (var row in rows)
                {
                    row.Status = "atualizando...";
                    var (ok, text) = await backend.Install(row.Update.Id, true, cts!.Token);
                    row.Status = text;
                    // Atualizou: sai da lista e o número da aba diminui.
                    if (ok)
                        Updates.Remove(row);
                }
                Message = "Pronto. Alguns programas pedem para fechar e abrir de novo.";
            }
            catch (OperationCanceledException)
            {
                Message = "Parado.";
                foreach (var r in rows.Where(r => r.Status == "atualizando..."))
                    r.Status = "parado";
            }
            finally { End(); }
        }, m => Message = m, "atualizar os programas");
    }

    /// <summary>Abre a página de drivers da NVIDIA pelo Explorer (o navegador abre como usuário comum, não como administrador).</summary>
    [RelayCommand]
    private void OpenDriverPage()
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer) { ArgumentList = { "https://www.nvidia.com/pt-br/drivers/" }, UseShellExecute = false })?.Dispose();
    }

    [RelayCommand]
    private void Stop() => cts?.Cancel();

    private bool Begin()
    {
        if (IsBusy || !WingetOk)
            return false;
        IsBusy = true;
        cts = new CancellationTokenSource();
        return true;
    }

    private void End()
    {
        IsBusy = false;
        cts?.Dispose();
        cts = null;
    }
}
