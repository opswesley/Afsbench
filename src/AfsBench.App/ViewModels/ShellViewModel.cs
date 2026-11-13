using AfsBench.Core.Drivers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AfsBench.App.ViewModels;

public sealed record NavItem(string Title, string Icon, ObservableObject Page);

public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IDriverInstaller? pawnIo;

    public ShellViewModel(Func<bool> isElevated, HardwareViewModel hardware, SensorsViewModel sensors,
        IDriverInstaller? pawnIo = null)
    {
        this.pawnIo = pawnIo;
        Hardware = hardware;
        Sensors = sensors;
        var elevated = isElevated();
        ShowAdminWarning = !elevated;
        // Sem administrador o aviso de admin já explica a falta dos sensores; não empilha dois avisos.
        ShowPawnIoWarning = elevated && pawnIo is not null && !pawnIo.IsInstalled();
        // "Visão geral" aponta para Hardware até a tela própria existir (fase da tela de live).
        NavItems =
        [
            new("Visão geral", "◆", hardware),
            new("Hardware", "▣", hardware),
            new("Sensores", "◉", sensors),
        ];
        SelectedNav = NavItems[0];
    }

    public HardwareViewModel Hardware { get; }
    public SensorsViewModel Sensors { get; }
    public IReadOnlyList<NavItem> NavItems { get; }
    public bool ShowAdminWarning { get; }
    public string AdminWarningText => "Sem permissão de administrador: temperaturas de CPU e da placa-mãe não vão aparecer.";

    public bool ShowPawnIoWarning { get; }
    [ObservableProperty] public partial string PawnIoText { get; private set; } =
        "Driver PawnIO não instalado: sem temperatura do processador e sem sensores da placa-mãe.";
    [ObservableProperty] public partial bool IsInstallingPawnIo { get; private set; }

    [ObservableProperty] public partial NavItem SelectedNav { get; set; }
    [ObservableProperty] public partial ObservableObject? CurrentPage { get; private set; }

    partial void OnSelectedNavChanged(NavItem value) => CurrentPage = value.Page;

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
