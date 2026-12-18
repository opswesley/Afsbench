using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class MonitorTendenciasView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public MonitorTendenciasView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // Quadro (ms) e VRAM vêm dos textos já formatados; a unidade some quando não há leitura.
    private void Atualizar(OverlayViewModel vm)
    {
        QuadroValor.Text = TecTextos.MsSemUnidade(vm.FrameTime);
        QuadroUnid.IsVisible = QuadroValor.Text != "-";
        VramValor.Text = string.IsNullOrWhiteSpace(vm.Vram) ? "-" : vm.Vram;
        VramUnid.Text = TecTextos.UnidadeVram(vm.VramUnit);
        VramUnid.IsVisible = VramValor.Text != "-";
    }
}
