using System.Collections.ObjectModel;
using System.Diagnostics;
using AfsBench.Core.Hardware;
using AfsBench.Windows.Apps;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed partial class CatalogRow(CatalogApp app, bool installed) : ObservableObject
{
    public CatalogApp App { get; } = app;
    public string Name => App.Name;
    public string Description => App.Description;
    [ObservableProperty] public partial bool Installed { get; set; } = installed;
    [ObservableProperty] public partial bool IsChecked { get; set; } = !installed && app.PreSelect;
    [ObservableProperty] public partial string Status { get; set; } = installed ? "já instalado" : "";
}

public sealed partial class UpdateRow(AppUpdate update) : ObservableObject
{
    public AppUpdate Update { get; } = update;
    public string Name => Update.Name;
    public string Versions => $"{Update.Version} para {Update.Available}";
    [ObservableProperty] public partial string Status { get; set; } = "";
}

/// <summary>
/// Aba Programas: instalar os essenciais depois de formatar, ver e aplicar atualizações (winget) e o driver de vídeo.
/// Tudo um programa por vez, mostrando o resultado de cada um.
/// </summary>
public sealed partial class AppsViewModel : ObservableObject
{
    private readonly Func<HardwareInventory?> inventory;
    private CancellationTokenSource? cts;

    public AppsViewModel(Func<HardwareInventory?> inventory)
    {
        this.inventory = inventory;
        WingetOk = Winget.Available;
        var installed = WingetOk ? Winget.InstalledNames() : [];
        Catalog = [.. Winget.Catalog.Select(a => new CatalogRow(a, Winget.IsInstalled(a, installed)))];
    }

    public IReadOnlyList<CatalogRow> Catalog { get; }
    public ObservableCollection<UpdateRow> Updates { get; } = [];
    public bool WingetOk { get; }

    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial string? Message { get; private set; }

    public string DriverText => inventory()?.Gpus.FirstOrDefault() is { } g
        ? $"{g.Name}: driver {g.DriverVersion ?? "?"}" + (g.DriverDate is { } d ? $", de {d:dd/MM/yyyy}" : "")
        : "Placa de vídeo ainda não lida.";

    [RelayCommand]
    private async Task InstallSelectedAsync()
    {
        if (!Begin())
            return;
        try
        {
            foreach (var row in Catalog.Where(r => r.IsChecked && !r.Installed))
            {
                row.Status = "instalando...";
                var (ok, text) = await Winget.InstallAsync(row.App.WingetId, cts!.Token);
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
            var list = await Winget.UpdatesAsync(cts!.Token);
            Updates.Clear();
            foreach (var u in list)
                Updates.Add(new UpdateRow(u));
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
                row.Status = (await Winget.InstallAsync(row.Update.Id, cts!.Token, upgrade: true)).Message;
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
