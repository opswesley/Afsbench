using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class PlacarFpsView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public PlacarFpsView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        Regua.Minimo = LoteBTextos.Numero(vm.Min);
        Regua.Media = LoteBTextos.Numero(vm.Average);
        Regua.Maximo = LoteBTextos.Numero(vm.Max);
        Regua.Agora = LoteBTextos.Numero(vm.Fps);
        var rec = LoteBTextos.Rec(vm.RecordingText);
        Rec.Text = rec;
        Rec.IsVisible = rec is not null;
        Logo.IsVisible = vm.ShowLogo;
        NomeJogo.IsVisible = LoteBTextos.TemNome(vm);
        Cabecalho.IsVisible = Logo.IsVisible || NomeJogo.IsVisible;
    }
}
