using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class PlacaCpuView : UserControl
{
    public PlacaCpuView()
    {
        InitializeComponent();
        // Clock, consumo, VRAM e ventoinha não têm fração pronta no modelo: sai dos textos já formatados.
        MesaNumeros.Ligar(this, vm =>
        {
            BarClockGpu.Value = MesaNumeros.Fracao(vm.GpuClock, 3000);
            BarConsumo.Value = MesaNumeros.Fracao(vm.GpuPower, 250);
            BarVram.Value = MesaNumeros.Total(vm.VramUnit) is { } total ? MesaNumeros.Fracao(vm.Vram, total) : 0;
            BarClockCpu.Value = MesaNumeros.Fracao(vm.CpuClock, 5);
            BarVentoinha.Value = MesaNumeros.Ventoinha(vm.FanText);
        });
    }
}
