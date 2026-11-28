using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace AfsBench.App.Devices;

/// <summary>Aviso pequeno no canto inferior direito, que some sozinho em 5 s e não rouba o foco do jogo.</summary>
public partial class ToastWindow : Window
{
    private readonly DispatcherTimer hide;

    public ToastWindow()
    {
        InitializeComponent();
        hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        hide.Tick += (_, _) => { hide.Stop(); Hide(); };
    }

    public void Notify(string title, string text, bool arrived) =>
        Notify(title, text, arrived ? "Icon.plug" : "Icon.unplug"); // conectou / desconectou

    public void Notify(string title, string text, string iconKey)
    {
        Heading.Text = title;
        Body.Text = text;
        Glyph.Data = (Geometry?)(Application.Current?.FindResource(iconKey));
        if (!IsVisible)
            Show();
        if (Screens.Primary is { } screen)
        {
            var area = screen.WorkingArea;
            var s = screen.Scaling;
            Position = new PixelPoint(area.Right - (int)(Bounds.Width * s) - (int)(16 * s), area.Bottom - (int)(Bounds.Height * s) - (int)(16 * s));
        }
        hide.Stop();
        hide.Start();
    }
}
