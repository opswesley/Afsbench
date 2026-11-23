using Avalonia.Controls;
using Avalonia.Input.Platform;

namespace AfsBench.App.Views;

/// <summary>Hardware > Peças. A cópia da ficha vai pelo Clipboard da janela.</summary>
public partial class HardwareView : UserControl
{
    public HardwareView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ViewModels.HardwareViewModel vm)
            vm.CopyText ??= CopyAsync;
    }

    private async Task<bool> CopyAsync(string text)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            return false;
        await clipboard.SetTextAsync(text);
        return true;
    }
}
