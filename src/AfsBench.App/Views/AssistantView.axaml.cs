using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Threading;
using AfsBench.App.ViewModels;

namespace AfsBench.App.Views;

public partial class AssistantView : UserControl
{
    private INotifyCollectionChanged? ouvindo;

    public AssistantView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Ligar();
    }

    // Toda mensagem nova (minha ou do AfsBench) leva a lista para o fim, para a última aparecer sempre.
    private void Ligar()
    {
        if (ouvindo is not null)
            ouvindo.CollectionChanged -= MensagensMudaram;
        ouvindo = (DataContext as AssistantViewModel)?.Messages;
        if (ouvindo is not null)
            ouvindo.CollectionChanged += MensagensMudaram;
    }

    private void MensagensMudaram(object? sender, NotifyCollectionChangedEventArgs e) =>
        Dispatcher.UIThread.Post(() => Rolagem.ScrollToEnd(), DispatcherPriority.Background);
}
