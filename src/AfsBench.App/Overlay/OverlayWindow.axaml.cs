using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>Janela transparente do overlay. Quem decide mostrar, esconder e onde fica é o <see cref="OverlayController"/>.</summary>
public partial class OverlayWindow : Window
{
    private string? style;
    private double scale = -1;
    private bool light;

    public OverlayWindow() => InitializeComponent();

    public OverlayWindow(OverlayViewModel vm) : this()
    {
        DataContext = vm;
        Apply(vm);
    }

    /// <summary>Troca o modelo e a escala só quando mudam (o resto vem por binding).</summary>
    public void Apply(OverlayViewModel vm)
    {
        // O modelo é refeito ao trocar de estilo ou de modo leve (sem o brilho, o desenho volta ao normal ao desligar).
        if (vm.Style != style || vm.LightMode != light)
        {
            style = vm.Style;
            light = vm.LightMode;
            Body.Content = OverlayCatalog.Get(style).Create();
            Classes.Set(AfsBench.App.Theme.LightMode.ClassName, light);
            if (light)
                StripEffects(Body);
        }
        if (vm.Scale != scale)
        {
            scale = vm.Scale;
            Scaler.LayoutTransform = new ScaleTransform(scale, scale);
        }
    }

    /// <summary>
    /// Modo leve: tira o brilho (desfoque) dos números e as sombras dos painéis. Os modelos põem o efeito direto
    /// no elemento, então não dá para anular por estilo: zera em cada elemento do modelo.
    /// </summary>
    internal static void StripEffects(ILogical root)
    {
        foreach (var node in root.GetLogicalDescendants().Prepend(root))
        {
            if (node is Visual v)
                v.Effect = null;
            if (node is Border b)
                b.BoxShadow = default;
        }
    }
}
