using Avalonia.Controls;
using AfsBench.App.Controls;
using AfsBench.App.ViewModels;

namespace AfsBench.App.Views;

public partial class ShellView : Window
{
    public ShellView()
    {
        InitializeComponent();
        AfsBench.App.Theme.VidroJanela.Registrar(this);
        LigarBalao();
    }

    // ---- Balão do assistente: arrastar de verdade, clicar no ícone abre, minimizar volta ao ícone ----

    private const double BubbleMargin = 12;
    private const double DragThreshold = 4;
    private bool dragging, moved;
    private Avalonia.Point pressAt, originAt;

    private void LigarBalao()
    {
        Bubble.SizeChanged += (_, _) => PosicionarBalao();
        BubbleLayer.SizeChanged += (_, _) => PosicionarBalao();
        foreach (var handle in new Avalonia.Controls.Control[] { BubbleIcon, BubbleHandle })
        {
            handle.AddHandler(PointerPressedEvent, BalaoPressionado, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: false);
            handle.AddHandler(PointerMovedEvent, BalaoMovido, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
            handle.AddHandler(PointerReleasedEvent, BalaoSolto, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        }
    }

    /// <summary>Leva o balão para onde a posição guardada (0 a 1) aponta, sempre dentro da janela.</summary>
    private void PosicionarBalao()
    {
        if (DataContext is not ShellViewModel vm)
            return;
        // O painel nunca fica maior que a janela (senão a barra de cima escapa para fora).
        if (BubbleLayer.Bounds.Width > 0 && BubbleLayer.Bounds.Height > 0)
        {
            BubblePanel.Width = Math.Min(400, Math.Max(240, BubbleLayer.Bounds.Width - 2 * BubbleMargin));
            BubblePanel.Height = Math.Min(620, Math.Max(240, BubbleLayer.Bounds.Height - 2 * BubbleMargin));
        }
        if (Bubble.Bounds.Width <= 0)
            return;
        var livreW = Math.Max(0, BubbleLayer.Bounds.Width - Bubble.Bounds.Width - 2 * BubbleMargin);
        var livreH = Math.Max(0, BubbleLayer.Bounds.Height - Bubble.Bounds.Height - 2 * BubbleMargin);
        Avalonia.Controls.Canvas.SetLeft(Bubble, BubbleMargin + vm.BubbleX * livreW);
        Avalonia.Controls.Canvas.SetTop(Bubble, BubbleMargin + vm.BubbleY * livreH);
    }

    private void BalaoPressionado(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (sender is not Avalonia.Controls.Control c || !e.GetCurrentPoint(c).Properties.IsLeftButtonPressed)
            return;
        dragging = true;
        moved = false;
        pressAt = e.GetPosition(BubbleLayer);
        originAt = new Avalonia.Point(Avalonia.Controls.Canvas.GetLeft(Bubble), Avalonia.Controls.Canvas.GetTop(Bubble));
        e.Pointer.Capture(c);
    }

    private void BalaoMovido(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (!dragging)
            return;
        var d = e.GetPosition(BubbleLayer) - pressAt;
        if (!moved && Math.Abs(d.X) < DragThreshold && Math.Abs(d.Y) < DragThreshold)
            return;
        moved = true;
        var maxX = Math.Max(BubbleMargin, BubbleLayer.Bounds.Width - Bubble.Bounds.Width - BubbleMargin);
        var maxY = Math.Max(BubbleMargin, BubbleLayer.Bounds.Height - Bubble.Bounds.Height - BubbleMargin);
        Avalonia.Controls.Canvas.SetLeft(Bubble, Math.Clamp(originAt.X + d.X, BubbleMargin, maxX));
        Avalonia.Controls.Canvas.SetTop(Bubble, Math.Clamp(originAt.Y + d.Y, BubbleMargin, maxY));
    }

    private void BalaoSolto(object? sender, Avalonia.Input.PointerReleasedEventArgs e)
    {
        if (!dragging)
            return;
        dragging = false;
        e.Pointer.Capture(null);
        if (DataContext is not ShellViewModel vm)
            return;
        if (!moved)
        {
            // Clique sem arrastar: no ícone abre o painel (a barra de cima só serve para arrastar).
            if (ReferenceEquals(sender, BubbleIcon))
                vm.ToggleBubbleCommand.Execute(null);
            return;
        }

        var livreW = BubbleLayer.Bounds.Width - Bubble.Bounds.Width - 2 * BubbleMargin;
        var livreH = BubbleLayer.Bounds.Height - Bubble.Bounds.Height - 2 * BubbleMargin;
        var x = livreW > 0 ? (Avalonia.Controls.Canvas.GetLeft(Bubble) - BubbleMargin) / livreW : 1;
        var y = livreH > 0 ? (Avalonia.Controls.Canvas.GetTop(Bubble) - BubbleMargin) / livreH : 1;
        vm.BubbleDropped(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
    }

    // Como administrador, a barra de tarefas mostrava o ícone genérico de janela no lugar do "A".
    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } handle)
            AfsBench.Windows.WindowIcon.ApplyToTaskbar(handle.Handle);
    }

    // Em tela estreita o dock mostra só os ícones.
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        AtualizarDock(e.NewSize.Width);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        PosicionarBalao();
        AtualizarDock(Bounds.Width);
    }

    // Esc enquanto o painel espera uma tecla nova cancela só a espera: a gaveta fica aberta.
    private void OnSettingsDismissed(object? sender, DrawerDismissEventArgs e)
    {
        if (e.Reason == DrawerDismissReason.Escape && DataContext is ShellViewModel { Settings: { } panel } && panel.TakeEscape())
            e.Cancel = true;
    }

    // "Clique fora" fecha o Popup sem avisar o modelo (o Avalonia muda o IsOpen só localmente): sem isto o botão
    // Relatórios ficava marcado (escuro) junto com a tela atual. Aqui o modelo sempre acompanha o que está na tela.
    private void OnReportPopupClosed(object? sender, EventArgs e)
    {
        if (DataContext is ShellViewModel { ReportMenuOpen: true } vm)
            vm.ReportMenuOpen = false;
    }

    private void AtualizarDock(double largura)
    {
        if (DataContext is ShellViewModel vm)
            vm.DockLabelSize = ShellViewModel.DockFontSize(largura);
    }
}
