using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class PainelDivididoView : UserControl
{
    public PainelDivididoView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            MmmTxt.Text = TecBTextos.Mmm(vm);
            GpuTempTxt.Text = TecBTextos.Com(vm.GpuTemp, " °C");
            HotTxt.Text = vm.GpuHotspot is { } h ? TecBTextos.Com(h, " °C") : "-";
            GpuLoadTxt.Text = TecBTextos.Com(vm.GpuLoad, " %");
            PowerTxt.Text = TecBTextos.Com(vm.GpuPower, " W");
            GpuClockTxt.Text = TecBTextos.Com(vm.GpuClock, " MHz");
            VramTxt.Text = TecBTextos.Vram(vm).Replace(" / ", "/");
            CpuTempTxt.Text = TecBTextos.Com(vm.CpuTemp, " °C");
            CpuLoadTxt.Text = TecBTextos.Com(vm.CpuLoad, " %");
            CpuClockTxt.Text = TecBTextos.Com(vm.CpuClock, " GHz");
            RamTxt.Text = TecBTextos.Com(vm.Ram, " GB");
            RamPctTxt.Text = TecBTextos.Com(vm.RamPercent, " %");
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
