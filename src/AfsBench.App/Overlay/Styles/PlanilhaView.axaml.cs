using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class PlanilhaView : UserControl
{
    public PlanilhaView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            var (res, _, hz) = R2ATextos.Partes(vm.Resolution);
            ResTxt.Text = R2ATextos.OuTraco(res);
            // Na grade o Hz vai sem o "HZ" (o nome da linha já diz).
            HzTxt.Text = R2ATextos.OuTraco(hz.Replace(" HZ", "", StringComparison.OrdinalIgnoreCase).Trim());
            GpuTempTxt.Text = R2ATextos.Com(vm.GpuTemp, " °C");
            HotTxt.Text = vm.GpuHotspot is { } h ? R2ATextos.Com(h, " °C") : "-";
            GpuLoadTxt.Text = R2ATextos.Com(vm.GpuLoad, " %");
            PowerTxt.Text = R2ATextos.Com(vm.GpuPower, " W");
            GpuClockTxt.Text = R2ATextos.Com(vm.GpuClock, " MHz");
            // VramUnit já vem como " / 8 GB" (ou só " GB").
            VramTxt.Text = vm.Vram is "-" or "" ? "-" : vm.Vram + vm.VramUnit;
            CpuTempTxt.Text = R2ATextos.Com(vm.CpuTemp, " °C");
            CpuLoadTxt.Text = R2ATextos.Com(vm.CpuLoad, " %");
            CpuClockTxt.Text = R2ATextos.Com(vm.CpuClock, " GHz");
            RamTxt.Text = R2ATextos.Com(vm.Ram, " GB");
            RamPctTxt.Text = R2ATextos.Com(vm.RamPercent, " %");
            // REC só quando está gravando; a barra verde some se não sobra nada nela.
            string? rec = LoteBTextos.Rec(vm.RecordingText);
            Rec.Text = rec;
            Rec.IsVisible = rec is not null;
            Cabecalho.IsVisible = LoteBTextos.TemNome(vm) || vm.ShowLogo || rec is not null;
        });
    }
}
