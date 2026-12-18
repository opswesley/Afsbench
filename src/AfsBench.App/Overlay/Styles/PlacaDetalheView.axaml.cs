using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class PlacaDetalheView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public PlacaDetalheView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // VRAM "7,2 / 12 GB" e a barra dela saem dos textos já formatados.
    private void Atualizar(OverlayViewModel vm)
    {
        VramTexto.Text = TecTextos.VramCompleta(vm);
        BarraVram.Value = TecTextos.VramFracao(vm);
    }
}
