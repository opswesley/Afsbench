using System.Globalization;
using System.Text.RegularExpressions;
using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class GeForceVerticalView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public GeForceVerticalView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    private void Atualizar(OverlayViewModel vm)
    {
        VTemp.Text = LoteBTextos.Com(vm.GpuTemp, " °C");
        VUso.Text = LoteBTextos.Com(vm.GpuLoad, " %");
        VConsumo.Text = LoteBTextos.Com(vm.GpuPower, " W");
        VClock.Text = LoteBTextos.Com(vm.GpuClock, " MHz");
        VVram.Text = LoteBTextos.Com(vm.Vram, vm.VramUnit);
        // O modelo não traz fração pronta para consumo, clock e VRAM: calcula aqui (0 quando falta leitura)
        BConsumo.Value = Fracao(vm.GpuPower, 300);
        BClock.Value = Fracao(vm.GpuClock, 3000);
        BVram.Value = FracaoVram(vm.Vram, vm.VramUnit);
        Logo.IsVisible = vm.ShowLogo;
        GameName.IsVisible = LoteBTextos.TemNome(vm);
        GraphicsNote.IsVisible = !string.IsNullOrWhiteSpace(vm.GraphicsNote);
        Recording.Text = LoteBTextos.Rec(vm.RecordingText);
        Recording.IsVisible = Recording.Text is not null;
    }

    private static double Fracao(string? valor, double max) =>
        LoteBTextos.Numero(valor) is var v && double.IsFinite(v) ? Math.Clamp(v / max, 0, 1) : 0;

    /// <summary>VRAM usada sobre o total que vem na unidade (" / 8 GB"); sem total, 0.</summary>
    private static double FracaoVram(string? usada, string? unidade)
    {
        var m = Regex.Match(unidade ?? "", @"/\s*([\d.,]+)");
        if (!m.Success) return 0;
        bool Ler(string s, out double v) => double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        return Ler(usada ?? "", out var u) && Ler(m.Groups[1].Value, out var t) && t > 0 ? Math.Clamp(u / t, 0, 1) : 0;
    }
}
