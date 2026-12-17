using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RyzenPainelView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public RyzenPainelView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.CpuTemp, "°");
        VUso.Text = LoteBTextos.Com(vm.CpuLoad, "%");
        VClock.Text = LoteBTextos.Com(vm.CpuClock, " GHz");
        VRam.Text = vm.Ram == "-" ? "-" : vm.Ram + " GB" + (vm.RamPercent == "-" ? "" : " · " + vm.RamPercent + " %");
        // Logo e jogo dividem a linha: some a linha inteira quando os dois estão desligados
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        LinhaJogo.IsVisible = Logo.IsVisible || GameName.IsVisible;
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
    }
}
