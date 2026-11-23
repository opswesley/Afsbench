using Avalonia.Controls;
using Avalonia.Input.Platform;

namespace AfsBench.App.Views;

/// <summary>Hardware > Peças. A grade enche a altura da janela; a cópia da ficha vai pelo Clipboard da janela.</summary>
public partial class HardwareView : UserControl
{
    public HardwareView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ViewModels.HardwareViewModel vm)
            vm.CopyText ??= CopyAsync;
    }

    private async Task CopyAsync(string text)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(text);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        // A página enche a altura da janela (o último cartão de cada coluna estica); se não couber, a rolagem segue normal.
        Root.MinHeight = Math.Max(0, e.NewSize.Height - Root.Margin.Bottom);
    }
}
