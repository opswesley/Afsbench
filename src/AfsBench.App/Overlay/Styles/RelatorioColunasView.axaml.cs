using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RelatorioColunasView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public RelatorioColunasView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        Quadro.Text = LoteBTextos.Com(TecTextos.MsSemUnidade(vm.FrameTime), " ms");
        VramTexto.Text = TecTextos.VramCompleta(vm);
    }
}
