using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class FichaTecnicaView : UserControl
{
    public FichaTecnicaView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            var (res, hz) = TecBTextos.ResHz(vm);
            ResTxt.Text = res;
            HzTxt.Text = hz;
            LinhaRes.IsVisible = res.Length > 0;
            LinhaHz.IsVisible = hz.Length > 0;
            LinhaConfig.IsVisible = TecBTextos.TemConfig(vm);
            Ident.IsVisible = res.Length > 0 || hz.Length > 0 || LinhaConfig.IsVisible;
            string? rec = LoteBTextos.Rec(vm.RecordingText);
            Rec.Text = rec;
            Rec.IsVisible = rec is not null;
            GameName.IsVisible = LoteBTextos.TemNome(vm);
            Logo.IsVisible = vm.ShowLogo;
            Cabecalho.IsVisible = GameName.IsVisible || Logo.IsVisible || rec is not null;
        });
    }
}
