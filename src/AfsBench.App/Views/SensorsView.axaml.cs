using Avalonia.Controls;

namespace AfsBench.App.Views;

/// <summary>Hardware > Sensores. A página segue a altura visível, para os últimos cartões esticarem até embaixo.</summary>
public partial class SensorsView : UserControl
{
    public SensorsView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Root.MinHeight = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        };
    }
}
