using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RyzenFaixaView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public RyzenFaixaView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.CpuTemp, "°C");
        VUso.Text = LoteBTextos.Com(vm.CpuLoad, "%");
        VClock.Text = LoteBTextos.Com(vm.CpuClock, " GHz");
        VRam.Text = vm.Ram == "-" ? "-" : vm.Ram + " GB" + (vm.RamPercent == "-" ? "" : " · " + vm.RamPercent + "%");
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
        Extras.IsVisible = Logo.IsVisible || GameName.IsVisible || GraphicsNote.IsVisible || Recording.IsVisible;
    }
}
