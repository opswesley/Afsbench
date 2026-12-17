using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class LinhaTempoView : UserControl
{
    public LinhaTempoView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            var (_, altura, hz) = R2ATextos.Partes(vm.Resolution);
            AlturaTxt.Text = altura;
            TelaTxt.Text = hz;
            LinhaAltura.IsVisible = altura.Length > 0;
            LinhaTela.IsVisible = hz.Length > 0;
            string rodape = R2ATextos.Rodape(vm);
            RodapeTxt.Text = rodape;
            Rodape.IsVisible = rodape.Length > 0;
            Cabecalho.IsVisible = LoteBTextos.TemNome(vm) || vm.ShowLogo;
        });
    }
}
