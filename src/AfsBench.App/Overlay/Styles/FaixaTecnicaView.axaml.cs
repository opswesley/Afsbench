using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class FaixaTecnicaView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public FaixaTecnicaView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // Quadro em ms e a VRAM "7,2/12" (usada e total, sem a unidade que já está no rótulo) saem dos textos já formatados.
    private void Atualizar(OverlayViewModel vm)
    {
        Quadro.Text = TecTextos.MsSemUnidade(vm.FrameTime);
        ColunaHot.IsVisible = vm.GpuHotspot is not null;
        var total = MesaNumeros.Total(vm.VramUnit);
        string usada = string.IsNullOrWhiteSpace(vm.Vram) ? "-" : vm.Vram;
        Vram.Text = usada != "-" && total is { } t
            ? usada + "/" + t.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))
            : usada;
    }
}
