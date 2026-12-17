using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class TickadorView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public TickadorView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        var rec = LoteBTextos.Rec(vm.RecordingText);
        RecTexto.Text = rec;
        Etiqueta.IsVisible = rec is not null;
        Logo.IsVisible = vm.ShowLogo;
        NomeJogo.IsVisible = LoteBTextos.TemNome(vm);
    }
}
