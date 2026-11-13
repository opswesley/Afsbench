using AfsBench.App.Overlay.Styles;
using AfsBench.App.ViewModels;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>Janela transparente do overlay. Quem decide mostrar, esconder e onde fica é o <see cref="OverlayController"/>.</summary>
public partial class OverlayWindow : Window
{
    private string? style;
    private double scale = -1;

    public OverlayWindow() => InitializeComponent();

    public OverlayWindow(OverlayViewModel vm) : this()
    {
        DataContext = vm;
        Apply(vm);
    }

    /// <summary>Troca o modelo e a escala só quando mudam (o resto vem por binding).</summary>
    public void Apply(OverlayViewModel vm)
    {
        if (vm.Style != style)
        {
            style = vm.Style;
            Body.Content = style switch
            {
                "vidro-placa" => new VidroPlacaView(),
                "grande" => new GrandeView(),
                "medio" => new MedioView(),
                _ => new VidroView(),
            };
        }
        if (vm.Scale != scale)
        {
            scale = vm.Scale;
            Scaler.LayoutTransform = new ScaleTransform(scale, scale);
        }
    }
}
