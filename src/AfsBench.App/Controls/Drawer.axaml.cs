using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AfsBench.App.Controls;

/// <summary>Por onde a gaveta foi fechada.</summary>
public enum DrawerDismissReason { Outside, Close, Escape }

/// <summary>Pedido de fechar a gaveta. Quem ouve pode marcar <see cref="Cancel"/> para ela continuar aberta.</summary>
public sealed class DrawerDismissEventArgs(DrawerDismissReason reason) : EventArgs
{
    public DrawerDismissReason Reason { get; } = reason;
    public bool Cancel { get; set; }
}

/// <summary>
/// Gaveta que abre pela direita (580 de largura) sobre um véu escuro, com título e X no topo. Clicar fora, no X ou
/// apertar Esc dispara <see cref="Dismissed"/> e fecha (IsOpen volta a falso, inclusive na ligação). O fundo é o
/// cartão opaco (Afs.CardSolid), mesmo no ambiente Vidro.
/// </summary>
public class Drawer : ContentControl
{
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<Drawer, bool>(nameof(IsOpen), defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<Drawer, string?>(nameof(Title));

    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>Clicou fora, no X ou apertou Esc. Sem Cancel, a gaveta fecha logo depois.</summary>
    public event EventHandler<DrawerDismissEventArgs>? Dismissed;

    private Control? veil;
    private Button? close;
    private TopLevel? top;

    static Drawer()
    {
        // Fechada, não ocupa a tela nem recebe clique.
        IsOpenProperty.Changed.AddClassHandler<Drawer>((d, _) =>
        {
            d.IsVisible = d.IsOpen;
            // Aberta, o foco vai para o X: o teclado (Tab, Esc) passa a andar dentro da gaveta.
            if (d.IsOpen)
                Avalonia.Threading.Dispatcher.UIThread.Post(() => d.close?.Focus());
        });
    }

    public Drawer()
    {
        IsVisible = false;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (veil is not null)
            veil.PointerPressed -= OnVeilPressed;
        if (close is not null)
            close.Click -= OnCloseClick;
        veil = e.NameScope.Find<Control>("PART_Veil");
        close = e.NameScope.Find<Button>("PART_Close");
        if (veil is not null)
            veil.PointerPressed += OnVeilPressed;
        if (close is not null)
            close.Click += OnCloseClick;
    }

    // O Esc vale com o foco em qualquer lugar da janela (o foco pode ter ficado no botão do dock).
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        top = TopLevel.GetTopLevel(this);
        top?.AddHandler(KeyDownEvent, OnTopKeyDown, RoutingStrategies.Bubble);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        top?.RemoveHandler(KeyDownEvent, OnTopKeyDown);
        top = null;
    }

    private void OnTopKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsOpen || e.Handled || e.Key != Key.Escape)
            return;
        e.Handled = true;
        Dismiss(DrawerDismissReason.Escape);
    }

    private void OnVeilPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true;
        Dismiss(DrawerDismissReason.Outside);
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Dismiss(DrawerDismissReason.Close);

    /// <summary>Pede para fechar como se fosse pelo motivo dado.</summary>
    public void Dismiss(DrawerDismissReason reason)
    {
        if (!IsOpen)
            return;
        var args = new DrawerDismissEventArgs(reason);
        Dismissed?.Invoke(this, args);
        if (!args.Cancel)
            SetCurrentValue(IsOpenProperty, false);
    }
}
