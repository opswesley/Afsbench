using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RadeonPainelView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public RadeonPainelView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.GpuTemp, " °C");
        VUso.Text = LoteBTextos.Com(vm.GpuLoad, " %");
        VConsumo.Text = LoteBTextos.Com(vm.GpuPower, " W");
        VClock.Text = LoteBTextos.Com(vm.GpuClock, " MHz");
        VVram.Text = LoteBTextos.Com(vm.Vram, " GB");
        // Consumo, clock e VRAM não têm fração pronta no modelo: sai dos textos já formatados.
        BarConsumo.Value = MesaNumeros.Fracao(vm.GpuPower, 250);
        BarClock.Value = MesaNumeros.Fracao(vm.GpuClock, 3000);
        BarVram.Value = MesaNumeros.Total(vm.VramUnit) is { } total ? MesaNumeros.Fracao(vm.Vram, total) : 0;
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        LinhaJogo.IsVisible = Logo.IsVisible || GameName.IsVisible;
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
    }
}
