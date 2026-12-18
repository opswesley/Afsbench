using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class CartaoResultadoView : UserControl
{
    public CartaoResultadoView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            GpuTxt.Text = TecBTextos.Junta(" · ", TecBTextos.Com(vm.GpuTemp, " °C"), TecBTextos.Com(vm.GpuLoad, " %"), TecBTextos.Com(vm.GpuPower, " W"));
            VramTxt.Text = TecBTextos.Vram(vm);
            CpuTxt.Text = TecBTextos.Junta(" · ", TecBTextos.Com(vm.CpuTemp, " °C"), TecBTextos.Com(vm.CpuLoad, " %"), TecBTextos.Com(vm.CpuClock, " GHz"));
            RamTxt.Text = TecBTextos.Ram(vm);
            string rodape = TecBTextos.Rodape(vm);
            RodapeTxt.Text = rodape;
            Rodape.IsVisible = rodape.Length > 0;
            string? rec = LoteBTextos.Rec(vm.RecordingText);
            Rec.Text = rec;
            Rec.IsVisible = rec is not null;
            GameName.IsVisible = LoteBTextos.TemNome(vm);
            Logo.IsVisible = vm.ShowLogo;
            Cabecalho.IsVisible = GameName.IsVisible || Logo.IsVisible || rec is not null;
        });
    }
}
