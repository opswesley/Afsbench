using AfsBench.App.Overlay.Styles;
using AfsBench.App.ViewModels;
using AfsBench.Core.Games;
using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AfsBench.App.Overlay;

/// <summary>Miniatura de um modelo do overlay no seletor, com os números de exemplo e a cor escolhida.</summary>
public sealed class OverlayThumb : Decorator
{
    public static readonly StyledProperty<string?> StyleIdProperty = AvaloniaProperty.Register<OverlayThumb, string?>(nameof(StyleId));
    public static readonly StyledProperty<string?> AccentHexProperty = AvaloniaProperty.Register<OverlayThumb, string?>(nameof(AccentHex));

    private readonly OverlayViewModel vm = new();

    public OverlayThumb() => ClipToBounds = true;

    public string? StyleId
    {
        get => GetValue(StyleIdProperty);
        set => SetValue(StyleIdProperty, value);
    }

    public string? AccentHex
    {
        get => GetValue(AccentHexProperty);
        set => SetValue(AccentHexProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != StyleIdProperty && change.Property != AccentHexProperty)
            return;
        var settings = new OverlaySettings { Style = StyleId ?? "vidro", Accent = AccentHex ?? OverlaySettings.DefaultAccent, Fans = FanMode.Manual }.Normalize();
        vm.Apply(OverlayDataBuilder.Sample, settings);
        if (change.Property == StyleIdProperty)
        {
            Control view = settings.Style switch
            {
                "vidro-placa" => new VidroPlacaView(),
                "grande" => new GrandeView(),
                "medio" => new MedioView(),
                _ => new VidroView(),
            };
            view.DataContext = vm;
            Child = new Viewbox { Stretch = Stretch.Uniform, Child = view };
        }
    }
}
