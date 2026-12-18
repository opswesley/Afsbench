using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class TabelaDesempenhoView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public TabelaDesempenhoView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // A coluna MS de cada linha vem do fps correspondente (1000 / fps); o resto está ligado direto no XAML.
    private void Atualizar(OverlayViewModel vm)
    {
        MsAtual.Text = TecTextos.MsSemUnidade(vm.FrameTime);
        MsMin.Text = TecTextos.Ms(vm.Min);
        MsMedio.Text = TecTextos.Ms(vm.Average);
        MsMax.Text = TecTextos.Ms(vm.Max);
        MsLow.Text = TecTextos.Ms(vm.Low);
        MsPonto.Text = TecTextos.Ms(vm.PointOneLow);
    }
}
