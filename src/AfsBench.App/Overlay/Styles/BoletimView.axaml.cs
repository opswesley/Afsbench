using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class BoletimView : UserControl
{
    public BoletimView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            string rodape = R2ATextos.Rodape(vm);
            RodapeTxt.Text = rodape;
            Rodape.IsVisible = rodape.Length > 0;
            Cabecalho.IsVisible = LoteBTextos.TemNome(vm) || vm.ShowLogo;
        });
    }
}
