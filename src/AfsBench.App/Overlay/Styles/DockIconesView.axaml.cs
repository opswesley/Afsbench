using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class DockIconesView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public DockIconesView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        GpuValor.Text = LoteBTextos.Com(vm.GpuTemp, "°");
        CpuValor.Text = LoteBTextos.Com(vm.CpuTemp, "°");
        RamValor.Text = LoteBTextos.Com(vm.Ram, " GB");
        FanLegenda.Text = string.IsNullOrEmpty(vm.FanUnit) ? "FAN" : vm.FanUnit;
        ItemVentoinha.IsVisible = vm.ShowFans;
        Logo.IsVisible = vm.ShowLogo;
        NomeJogo.IsVisible = LoteBTextos.TemNome(vm);
        Legenda.IsVisible = Logo.IsVisible || NomeJogo.IsVisible;
    }
}
