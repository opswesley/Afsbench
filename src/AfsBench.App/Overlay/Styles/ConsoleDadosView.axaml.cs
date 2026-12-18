using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class ConsoleDadosView : UserControl
{
    public ConsoleDadosView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            MmmTxt.Text = TecBTextos.Mmm(vm, " / ");
            GpuTempTxt.Text = TecBTextos.TempHot(vm, " / ");
            GpuUsoTxt.Text = TecBTextos.UsoConsumo(vm, " / ");
            GpuClockTxt.Text = TecBTextos.Com(vm.GpuClock, " MHz");
            VramTxt.Text = TecBTextos.Vram(vm);
            CpuTxt.Text = TecBTextos.TempUso(vm, " / ");
            CpuClockTxt.Text = TecBTextos.Com(vm.CpuClock, " GHz");
            RamTxt.Text = TecBTextos.Falta(vm.Ram) ? "-" : vm.Ram + " GB" + (TecBTextos.Falta(vm.RamPercent) ? "" : $" ({vm.RamPercent} %)");
            string rodape = TecBTextos.Rodape(vm);
            RodapeTxt.Text = "cfg: " + rodape;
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
