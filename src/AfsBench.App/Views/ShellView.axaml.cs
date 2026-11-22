using Avalonia.Controls;
using AfsBench.App.ViewModels;

namespace AfsBench.App.Views;

public partial class ShellView : Window
{
    public ShellView() => InitializeComponent();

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

    private void AtualizarDock(double largura)
    {
        if (DataContext is ShellViewModel vm)
            vm.DockLabels = ShellViewModel.ShowDockLabels(largura);
    }
}
