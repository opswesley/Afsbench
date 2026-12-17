using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class MesaView : UserControl
{
    public MesaView()
    {
        InitializeComponent();
        // Consumo, clock e VRAM não têm fração pronta no modelo: sai dos textos já formatados.
        MesaNumeros.Ligar(this, vm =>
        {
            BarConsumo.Value = MesaNumeros.Fracao(vm.GpuPower, 250);
            BarClock.Value = MesaNumeros.Fracao(vm.GpuClock, 3000);
            BarVram.Value = MesaNumeros.Total(vm.VramUnit) is { } total ? MesaNumeros.Fracao(vm.Vram, total) : 0;
        });
    }
}
