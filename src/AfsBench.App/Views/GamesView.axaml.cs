using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AfsBench.App.Views;

public partial class GamesView : UserControl
{
    public GamesView() => InitializeComponent();

    /// <summary>Escolheu um jogo no menu RELATÓRIO: fecha o menu (o comando do botão gera o relatório).</summary>
    private void ReportItem_Click(object? sender, RoutedEventArgs e) => ReportButton.Flyout?.Hide();
}
