using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class LabQuadrosView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public LabQuadrosView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // Os ms de cada quadradinho e o limite do gráfico vêm dos fps; o resto está ligado direto no XAML.
    private void Atualizar(OverlayViewModel vm)
    {
        var ft = vm.FrameTime ?? "-";
        var ms = ft.EndsWith(" ms", StringComparison.Ordinal) ? ft[..^3] : ft;
        TempoValor.Text = ms;
        TempoUnidade.IsVisible = ms != "-";
        MsMedia.Text = LoteBTextos.TextoMs(vm.Average);
        MsLow.Text = LoteBTextos.TextoMs(vm.Low);
        MsPonto.Text = LoteBTextos.TextoMs(vm.PointOneLow);
        Grafico.Limite = LoteBTextos.MsDeFps(vm.PointOneLow) ?? double.NaN;
        Logo.IsVisible = vm.ShowLogo;
        NomeJogo.IsVisible = LoteBTextos.TemNome(vm);
        Cabecalho.IsVisible = Logo.IsVisible || NomeJogo.IsVisible;
    }
}
