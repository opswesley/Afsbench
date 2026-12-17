using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RadarView : UserControl
{
    public RadarView()
    {
        InitializeComponent();
        // O anel da VRAM não tem fração pronta no modelo: sai do texto usado e do total (" / 8 GB").
        MesaNumeros.Ligar(this, vm =>
            AnelVram.Fraction = MesaNumeros.Total(vm.VramUnit) is { } total ? MesaNumeros.Fracao(vm.Vram, total) : 0);
    }
}
