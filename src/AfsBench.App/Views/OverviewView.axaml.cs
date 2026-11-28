using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;

namespace AfsBench.App.Views;

/// <summary>
/// Início. Os cartões se reorganizam pela largura, como as regras @container do modelo: largo (acima de 1750) tudo em
/// duas linhas; médio (acima de 1450) a placa-mãe ganha a linha inteira; estreito (1366) duas colunas, com a placa
/// de vídeo e o Sistema na largura toda.
/// </summary>
public partial class OverviewView : UserControl
{
    /// <summary>Jeito dos cartões: 0 estreito, 1 médio, 2 largo.</summary>
    public static int LayoutFor(double width) => width > 1750 ? 2 : width > 1450 ? 1 : 0;

    private int current = -1;

    public OverviewView()
    {
        InitializeComponent();
        Arrange(2);
    }

    // A etiqueta de saúde do topo abre e fecha a lista de avisos.
    private void OnStatusPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (DataContext is ViewModels.OverviewViewModel vm)
            vm.ToggleStatusCommand.Execute(null);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange(LayoutFor(e.NewSize.Width));
        // A página enche a altura da janela (a linha 2 estica); se não couber, a rolagem segue normal.
        Root.MinHeight = Math.Max(0, e.NewSize.Height - Root.Margin.Bottom);
    }

    private void Arrange(int mode)
    {
        if (mode == current)
            return;
        current = mode;

        static void Put(Control c, int row, int col, int span = 1)
        {
            Grid.SetRow(c, row);
            Grid.SetColumn(c, col);
            Grid.SetColumnSpan(c, span);
        }

        Row1.ColumnDefinitions = mode == 0 ? new ColumnDefinitions("*,*") : new ColumnDefinitions("1.2*,0.9*,*");
        Row1.RowDefinitions = mode == 0 ? new RowDefinitions("Auto,Auto") : new RowDefinitions("*");
        // No largo as duas linhas dividem a altura da janela; nos outros a página rola e cada linha fica do tamanho dela.
        var linha = mode == 2 ? GridLength.Star : GridLength.Auto;
        Root.RowDefinitions[1].Height = linha;
        Root.RowDefinitions[2].Height = linha;
        Put(CpuCard, 0, 0);
        Put(RamCard, 0, 1);
        if (mode == 0) Put(GpuCard, 1, 0, 2);
        else Put(GpuCard, 0, 2);
        // Na largura toda, os 6 quadros da placa de vídeo ficam numa linha só.
        var columns = mode == 0 ? 6 : 3;
        GpuGrid.ItemsPanel = new FuncTemplate<Panel?>(() => new UniformGrid { Columns = columns });

        // Placa-mãe: no largo, o desenho cresce com o cartão e a ficha fica com 290 ao lado; nos outros o cartão já
        // ocupa a linha toda, então o desenho fica no tamanho do modelo e a ficha ganha até 560.
        if (mode == 2)
        {
            // Troca só as larguras (trocar a lista inteira deixava a coluna Auto com largura zero).
            BoardGrid.ColumnDefinitions[0].Width = GridLength.Star;
            BoardGrid.ColumnDefinitions[1].Width = new GridLength(290);
            BoardArt.Width = double.NaN;
            BoardArt.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            BoardFicha.MaxWidth = double.PositiveInfinity;
        }
        else
        {
            BoardGrid.ColumnDefinitions[0].Width = GridLength.Auto;
            BoardGrid.ColumnDefinitions[1].Width = GridLength.Star;
            BoardArt.Width = 440;
            BoardArt.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            BoardFicha.MaxWidth = 560;
            BoardFicha.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        }
        if (mode == 2) BoardFicha.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;

        switch (mode)
        {
            case 2:
                Row2.ColumnDefinitions = new ColumnDefinitions("2.4*,*,*,*");
                Row2.RowDefinitions = new RowDefinitions("*");
                Put(BoardCard, 0, 0);
                Put(MonCard, 0, 1);
                Put(DiskCard, 0, 2);
                Put(SysCard, 0, 3);
                break;
            case 1:
                Row2.ColumnDefinitions = new ColumnDefinitions("*,*,*");
                Row2.RowDefinitions = new RowDefinitions("Auto,*");
                Put(BoardCard, 0, 0, 3);
                Put(MonCard, 1, 0);
                Put(DiskCard, 1, 1);
                Put(SysCard, 1, 2);
                break;
            default:
                Row2.ColumnDefinitions = new ColumnDefinitions("*,*");
                Row2.RowDefinitions = new RowDefinitions("Auto,Auto,*");
                Put(BoardCard, 0, 0, 2);
                Put(MonCard, 1, 0);
                Put(DiskCard, 1, 1);
                Put(SysCard, 2, 0, 2);
                break;
        }
    }
}
