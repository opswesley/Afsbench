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
        Row1.RowDefinitions = mode == 0 ? new RowDefinitions("Auto,Auto") : new RowDefinitions("Auto");
        Put(CpuCard, 0, 0);
        Put(RamCard, 0, 1);
        if (mode == 0) Put(GpuCard, 1, 0, 2);
        else Put(GpuCard, 0, 2);
        // Na largura toda, os 6 quadros da placa de vídeo ficam numa linha só.
        var columns = mode == 0 ? 6 : 3;
        GpuGrid.ItemsPanel = new FuncTemplate<Panel?>(() => new UniformGrid { Columns = columns });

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
