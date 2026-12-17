using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class FichaJogoView : UserControl
{
    public FichaJogoView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            var (res, _, hz) = R2ATextos.Partes(vm.Resolution);
            ResVal.Text = res;
            HzVal.Text = hz;
            ResLbl.IsVisible = ResVal.IsVisible = res.Length > 0;
            HzLbl.IsVisible = HzVal.IsVisible = hz.Length > 0;
            bool temConfig = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
            // Sem resolução, Hz nem configuração, o bloco inteiro some (sem moldura vazia).
            Cfg.IsVisible = res.Length > 0 || hz.Length > 0 || temConfig;
            Cabecalho.IsVisible = LoteBTextos.TemNome(vm) || vm.ShowLogo;
        });
    }
}
