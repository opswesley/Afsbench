using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class PlacaAmbarView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public PlacaAmbarView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.GpuTemp, "°");
        VUso.Text = LoteBTextos.Com(vm.GpuLoad, "%");
        VConsumo.Text = LoteBTextos.Com(vm.GpuPower, " W");
        VVram.Text = LoteBTextos.Com(vm.Vram, " GB");
        // Ventoinha: com número ("1340 RPM") ou palavra ("PARADA"); some se a ventoinha estiver desligada nas opções.
        Ventoinha.Text = vm.ShowFans ? $"VENTOINHA {vm.FanText} {vm.FanUnit}".TrimEnd() : "";
        Ventoinha.IsVisible = vm.ShowFans;
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        LinhaJogo.IsVisible = Logo.IsVisible || GameName.IsVisible;
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
    }
}
