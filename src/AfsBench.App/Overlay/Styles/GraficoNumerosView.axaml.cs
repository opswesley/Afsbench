using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class GraficoNumerosView : UserControl
{
    public GraficoNumerosView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            GpuTempTxt.Text = TecBTextos.TempHot(vm, " / ").Replace(" °C", "");
            GpuLoadTxt.Text = TecBTextos.Com(vm.GpuLoad, " %");
            PowerTxt.Text = vm.GpuPower;
            GpuClockTxt.Text = vm.GpuClock;
            VramTxt.Text = TecBTextos.Falta(vm.Vram) ? "-" : vm.Vram + vm.VramUnit.Replace(" GB", "").Replace(" / ", "/");
            CpuTxt.Text = TecBTextos.Junta(" · ", vm.CpuTemp, vm.CpuLoad);
            var (res, hz) = TecBTextos.ResHz(vm);
            RodapeTxt.Text = string.Join(" · ", new[] { res, hz }.Where(s => s.Length > 0));
            RodapeTxt.IsVisible = RodapeTxt.Text.Length > 0;
            Config.IsVisible = TecBTextos.TemConfig(vm);
            Rodape.IsVisible = RodapeTxt.IsVisible || Config.IsVisible;
            string? rec = LoteBTextos.Rec(vm.RecordingText);
            Rec.Text = rec;
            Rec.IsVisible = rec is not null;
            GameName.IsVisible = LoteBTextos.TemNome(vm);
            Logo.IsVisible = vm.ShowLogo;
            Cabecalho.IsVisible = GameName.IsVisible || Logo.IsVisible || rec is not null;
        });
    }
}
