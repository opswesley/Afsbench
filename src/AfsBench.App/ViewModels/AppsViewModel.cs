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
    IReadOnlyDictionary<string, string> IconFiles,
    Func<string, IconPixels?> ExeIcon,
    Func<CancellationToken, Task<IReadOnlyList<AppUpdate>>> Updates,
    Func<string, CancellationToken, Task<IReadOnlyList<WingetPackage>>> Search,
    Func<string, bool, CancellationToken, Task<(bool Ok, string Message)>> Install)
{
    /// <summary>O de verdade: winget, registro e o ícone do .exe pelo Windows.</summary>
    public static AppsBackend Real()
    {
        var ok = Winget.Available;
        return new AppsBackend(ok, ok ? Winget.InstalledNames() : [], ok ? Winget.InstalledIconFiles() : new Dictionary<string, string>(),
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
    }

    private void OnUpdatesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(UpdatesCount));
        OnPropertyChanged(nameof(HasUpdates));
        OnPropertyChanged(nameof(NoUpdates));
    }

    /// <summary>
    /// Programa já instalado mostra o ícone do próprio .exe (o que o Windows usa), que vale mais que o guardado.
    /// Lê em segundo plano, para a tela abrir sem esperar.
    /// </summary>
    private void LoadInstalledIcons()
    {
        var wanted = Catalog.Where(r => r.Installed).Select(r => (Row: r, File: IconFileFor(r.App))).Where(x => x.File is not null).ToList();
        if (wanted.Count == 0)
            return;
        _ = Task.Run(() =>
        {
            foreach (var (row, file) in wanted)
            {
                IconPixels? px;
                try { px = backend.ExeIcon(file!); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { px = null; }
                if (px is not null)
                    Dispatcher.UIThread.Post(() => row.Icon = AppIcons.FromPixels(px));
            }
        });
    }

    private string? IconFileFor(CatalogApp app)
    {
        foreach (var prefix in app.DisplayPrefix.Split('|'))
            foreach (var (name, file) in backend.IconFiles)
                if (prefix.StartsWith('=') ? name.Equals(prefix[1..], StringComparison.OrdinalIgnoreCase) : name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return file;
        return null;
    }

    /// <summary>Monta as cinco colunas: os programas em ordem, cada categoria com o título, cortando por altura igual.</summary>
    private void Filter()
    {
        var q = Search.Trim();
        var groups = Catalog
            .Where(r => q.Length == 0 || r.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase)
                        || r.Description.Contains(q, StringComparison.CurrentCultureIgnoreCase) || r.Category.Contains(q, StringComparison.CurrentCultureIgnoreCase))
            .GroupBy(r => r.Category).ToList();
        var total = groups.Sum(g => HeaderHeight + g.Count() * RowHeight);
        var target = Math.Max(total / ColumnCount, RowHeight);
        var cols = Enumerable.Range(0, ColumnCount).Select(_ => new List<ColumnEntry>()).ToList();
        double done = 0;
        foreach (var g in groups)
        {
            // O título vai para a coluna do primeiro programa da categoria; se a categoria passa para a coluna seguinte, o resto segue sem título.
            var header = true;
            foreach (var row in g)
            {
                var col = Math.Min(ColumnCount - 1, (int)((done + HeaderHeight + RowHeight / 2) / target));
                if (header)
                {
                    cols[col].Add(new ColumnEntry(g.Key, null));
                    header = false;
                    done += HeaderHeight;
                }
                cols[col].Add(new ColumnEntry(null, row));
                done += RowHeight;
            }
        }
        Columns.Clear();
        foreach (var c in cols)
            Columns.Add(new AppColumn(c));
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
        try
        {
            var list = await backend.Search(Search, cts!.Token);
            SearchResults.Clear();
            foreach (var p in list.Take(30))
                SearchResults.Add(new SearchRow(p));
            NotifyResults();
            Message = list.Count == 0 ? "O winget não achou nada com esse nome." : $"{list.Count} resultado(s) no winget" + (list.Count > 30 ? " (mostrando 30)." : ".");
        }
        catch (OperationCanceledException) { Message = "Parado."; }
        finally { End(); }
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
        try
        {
            row.Status = "instalando...";
            row.Status = (await backend.Install(row.Package.Id, false, cts!.Token)).Message;
        }
        catch (OperationCanceledException) { row.Status = "parado"; }
        finally { End(); }
    }

    [RelayCommand]
    private async Task InstallSelectedAsync()
    {
        if (!Begin())
            return;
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
                }
            }
            Message = "Pronto. Veja o resultado ao lado de cada programa.";
        }
        catch (OperationCanceledException) { Message = "Parado."; }
        finally { End(); }
    }

    [RelayCommand]
    private async Task FindUpdatesAsync()
    {
        if (!Begin())
            return;
        Message = "Perguntando ao winget o que tem versão nova (leva alguns segundos)...";
        try
        {
            var list = await backend.Updates(cts!.Token);
            Updates.Clear();
            foreach (var u in list)
                Updates.Add(new UpdateRow(u, Catalog.FirstOrDefault(r => r.App.WingetId.Equals(u.Id, StringComparison.OrdinalIgnoreCase))));
            Message = list.Count == 0 ? "Tudo atualizado (entre os programas que o winget conhece)." : $"{list.Count} programa(s) com versão nova.";
        }
        catch (OperationCanceledException) { Message = "Parado."; }
        finally { End(); }
    }

    [RelayCommand]
    private Task UpdateOneAsync(UpdateRow row) => UpdateRows([row]);

    [RelayCommand]
    private Task UpdateAllAsync() => UpdateRows([.. Updates]);

    private async Task UpdateRows(IReadOnlyList<UpdateRow> rows)
    {
        if (!Begin())
            return;
        try
        {
            foreach (var row in rows)
            {
                row.Status = "atualizando...";
                row.Status = (await backend.Install(row.Update.Id, true, cts!.Token)).Message;
            }
            Message = "Pronto. Alguns programas pedem para fechar e abrir de novo.";
        }
        catch (OperationCanceledException) { Message = "Parado."; }
        finally { End(); }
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
