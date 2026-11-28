using AfsBench.App.Controls;
using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Views;

/// <summary>
/// Jogos > Biblioteca: grade de capas 2:3. Só as capas visíveis existem (ItemsRepeater virtualiza) e a imagem de cada
/// uma é aberta quando o cartão aparece e solta quando ele sai da tela.
/// </summary>
public partial class LibraryView : UserControl
{
    public LibraryView()
    {
        InitializeComponent();
        Capas.ItemPrepared += (_, e) =>
        {
            if (DataContext is LibraryViewModel vm && e.Item is LibraryRow row)
                vm.CardShown(row);
        };
        Capas.ItemClearing += (_, e) =>
        {
            if (DataContext is LibraryViewModel vm && e.Item is LibraryRow row)
                vm.CardHidden(row);
        };
    }

    // Fechar a gaveta (X, fora ou Esc) sem salvar é Cancelar; quem fecha de fato é o IsEditing da ligação.
    private void OnProfileDismissed(object? sender, DrawerDismissEventArgs e)
    {
        e.Cancel = true;
        if (DataContext is LibraryViewModel vm)
            vm.CloseProfileCommand.Execute(null);
    }
}
