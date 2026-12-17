using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RadeonLargaView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public RadeonLargaView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.GpuTemp, "°");
        VHotspot.Text = LoteBTextos.Com(vm.GpuHotspot, "°");
        VUso.Text = LoteBTextos.Com(vm.GpuLoad, "%");
        VConsumo.Text = LoteBTextos.Com(vm.GpuPower, " W");
        VClock.Text = LoteBTextos.Com(vm.GpuClock, "");
        // Como na galeria: "5,1/8" (usado/total, em GB); sem total sai só o usado.
        VVram.Text = LoteBTextos.Com(vm.Vram, vm.VramUnit.Replace(" GB", "").Replace(" ", ""));
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
        Extras.IsVisible = Logo.IsVisible || GameName.IsVisible || GraphicsNote.IsVisible || Recording.IsVisible;
    }
}
