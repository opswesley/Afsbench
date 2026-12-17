using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class PlacaProcUnidosView : UserControl
{
    public PlacaProcUnidosView()
    {
        InitializeComponent();
        // VRAM compacta ("5,1/8"): o texto da unidade vem como " / 8 GB"; aqui sobra só o número do total.
        MesaNumeros.Ligar(this, vm =>
            VramCompacto.Text = MesaNumeros.Total(vm.VramUnit) is { } total
                ? vm.Vram + "/" + total.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))
                : vm.Vram);
    }
}
