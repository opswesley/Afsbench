using CommunityToolkit.Mvvm.ComponentModel;

namespace AfsBench.App.ViewModels;

public sealed record NavItem(string Title, string Icon, ObservableObject Page);

public sealed partial class ShellViewModel : ObservableObject
{
    public ShellViewModel(Func<bool> isElevated, HardwareViewModel hardware, SensorsViewModel sensors)
    {
        Hardware = hardware;
        Sensors = sensors;
        ShowAdminWarning = !isElevated();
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

    [ObservableProperty] public partial NavItem SelectedNav { get; set; }
    [ObservableProperty] public partial ObservableObject? CurrentPage { get; private set; }

    partial void OnSelectedNavChanged(NavItem value) => CurrentPage = value.Page;
}
