using System.Collections;
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.VisualTree;

namespace AfsBench.App.Controls;

/// <summary>Um cartão da <see cref="VirtualGrid"/> que apareceu ou saiu da tela.</summary>
public sealed class VirtualGridItemEventArgs(object? item, Control element) : EventArgs
{
    public object? Item { get; } = item;
    public Control Element { get; } = element;
}

/// <summary>
/// Grade de cartões iguais dentro de um ScrollViewer que só cria os cartões visíveis (mais uma fileira de folga).
/// Colunas inteiras: a célula mínima (MinItemWidth x MinItemHeight) cresce por igual até ocupar a largura toda.
/// Os modelos vêm de DataTemplates, como num ItemsControl.
/// </summary>
public sealed class VirtualGrid : Panel
{
    public static readonly StyledProperty<IList?> ItemsSourceProperty = AvaloniaProperty.Register<VirtualGrid, IList?>(nameof(ItemsSource));
    public static readonly StyledProperty<double> MinItemWidthProperty = AvaloniaProperty.Register<VirtualGrid, double>(nameof(MinItemWidth), 200);
    public static readonly StyledProperty<double> MinItemHeightProperty = AvaloniaProperty.Register<VirtualGrid, double>(nameof(MinItemHeight), 300);

    private readonly Dictionary<int, Control> realized = [];
    private ScrollViewer? scroller;
    private (int First, int Last) range = (-1, -1);
    private int columns = 1;
    private double cellW, cellH;

    static VirtualGrid()
    {
        ItemsSourceProperty.Changed.AddClassHandler<VirtualGrid>((g, e) => g.OnItemsChanged(e.OldValue as IList, e.NewValue as IList));
        AffectsMeasure<VirtualGrid>(MinItemWidthProperty, MinItemHeightProperty);
    }

    public IList? ItemsSource { get => GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public double MinItemWidth { get => GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }
    public double MinItemHeight { get => GetValue(MinItemHeightProperty); set => SetValue(MinItemHeightProperty, value); }

    /// <summary>O cartão foi criado para este item (já com o DataContext).</summary>
    public event EventHandler<VirtualGridItemEventArgs>? ItemPrepared;
    /// <summary>O cartão deste item vai embora (saiu da tela ou a lista mudou).</summary>
    public event EventHandler<VirtualGridItemEventArgs>? ItemClearing;

    /// <summary>Quantos cartões existem agora (existe para os testes).</summary>
    internal int RealizedCount => realized.Count;
    internal int Columns => columns;

    private void OnItemsChanged(IList? old, IList? now)
    {
        if (old is INotifyCollectionChanged o)
            o.CollectionChanged -= OnCollectionChanged;
        if (now is INotifyCollectionChanged n)
            n.CollectionChanged += OnCollectionChanged;
        Reset();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Reset();

    private void Reset()
    {
        foreach (var (i, el) in realized.ToList())
            Release(i, el);
        range = (-1, -1);
        InvalidateMeasure();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        scroller = this.FindAncestorOfType<ScrollViewer>();
        if (scroller is not null)
            scroller.ScrollChanged += OnScrolled;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (scroller is not null)
            scroller.ScrollChanged -= OnScrolled;
        scroller = null;
        Reset();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnScrolled(object? sender, ScrollChangedEventArgs e)
    {
        if (cellH > 0 && VisibleRange() != range)
            InvalidateMeasure();
    }

    private (int First, int Last) VisibleRange()
    {
        var count = ItemsSource?.Count ?? 0;
        var rows = (count + columns - 1) / columns;
        var top = scroller?.Offset.Y ?? 0;
        var height = scroller is { Viewport.Height: > 0 } s ? s.Viewport.Height : 1000;
        var firstRow = Math.Max(0, (int)(top / cellH) - 1);
        var lastRow = Math.Min(rows - 1, (int)((top + height) / cellH) + 1);
        return (firstRow * columns, Math.Min(count - 1, (lastRow + 1) * columns - 1));
    }

    private void Release(int index, Control element)
    {
        realized.Remove(index);
        ItemClearing?.Invoke(this, new VirtualGridItemEventArgs(element.DataContext, element));
        Children.Remove(element);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = ItemsSource?.Count ?? 0;
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : MinItemWidth * 4;
        columns = Math.Max(1, (int)(width / MinItemWidth));
        cellW = Math.Floor(width / columns * 10) / 10;
        cellH = MinItemHeight * cellW / MinItemWidth;
        var rows = (count + columns - 1) / columns;

        range = count == 0 ? (-1, -1) : VisibleRange();
        foreach (var (i, el) in realized.ToList())
            if (i < range.First || i > range.Last)
                Release(i, el);
        for (var i = Math.Max(0, range.First); i <= range.Last; i++)
        {
            if (realized.ContainsKey(i))
                continue;
            var item = ItemsSource![i];
            if (this.FindDataTemplate(item) is not { } template || template.Build(item) is not { } element)
                continue;
            element.DataContext = item;
            realized[i] = element;
            Children.Add(element);
            ItemPrepared?.Invoke(this, new VirtualGridItemEventArgs(item, element));
        }
        foreach (var el in realized.Values)
            el.Measure(new Size(cellW, cellH));
        return new Size(width, rows * cellH);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (i, el) in realized)
            el.Arrange(new Rect(i % columns * cellW, i / columns * cellH, cellW, cellH));
        return finalSize;
    }
}
