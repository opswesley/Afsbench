using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RadeonVerticalView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public RadeonVerticalView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.GpuTemp, " °C");
        VHotspot.Text = LoteBTextos.Com(vm.GpuHotspot, " °C");
        VUso.Text = LoteBTextos.Com(vm.GpuLoad, " %");
        VConsumo.Text = LoteBTextos.Com(vm.GpuPower, " W");
        VClock.Text = LoteBTextos.Com(vm.GpuClock, " MHz");
        VVram.Text = LoteBTextos.Com(vm.Vram, vm.VramUnit);
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        LinhaJogo.IsVisible = Logo.IsVisible || GameName.IsVisible;
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
    }
}
