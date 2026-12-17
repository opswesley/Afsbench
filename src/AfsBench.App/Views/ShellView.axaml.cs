using Avalonia.Controls;
using AfsBench.App.Controls;
using AfsBench.App.ViewModels;

namespace AfsBench.App.Views;

public partial class ShellView : Window
{
    public ShellView()
    {
        InitializeComponent();
        AfsBench.App.Theme.VidroJanela.Registrar(this);
    }

    // Como administrador, a barra de tarefas mostrava o ícone genérico de janela no lugar do "A".
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } handle)
            AfsBench.Windows.WindowIcon.ApplyToTaskbar(handle.Handle);
    }

    // Em tela estreita o dock mostra só os ícones.
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        AtualizarDock(e.NewSize.Width);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        AtualizarDock(Bounds.Width);
    }

    // Esc enquanto o painel espera uma tecla nova cancela só a espera: a gaveta fica aberta.
    private void OnSettingsDismissed(object? sender, DrawerDismissEventArgs e)
    {
        if (e.Reason == DrawerDismissReason.Escape && DataContext is ShellViewModel { Settings: { } panel } && panel.TakeEscape())
            e.Cancel = true;
    }

    private void AtualizarDock(double largura)
    {
        if (DataContext is ShellViewModel vm)
            vm.DockLabelSize = ShellViewModel.DockFontSize(largura);
    }
}
