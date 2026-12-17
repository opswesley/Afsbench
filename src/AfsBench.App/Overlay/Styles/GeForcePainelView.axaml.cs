using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class GeForcePainelView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public GeForcePainelView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.GpuTemp, " °C");
        VUso.Text = LoteBTextos.Com(vm.GpuLoad, " %");
        VConsumo.Text = LoteBTextos.Com(vm.GpuPower, " W");
        VVram.Text = LoteBTextos.Com(vm.Vram, vm.VramUnit);
        VClock.Text = LoteBTextos.Com(vm.GpuClock, " MHz");
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
    }
}
