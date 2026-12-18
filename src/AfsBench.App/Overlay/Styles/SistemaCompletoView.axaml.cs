using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class SistemaCompletoView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public SistemaCompletoView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // Tempo de quadro, resolução e os números da VRAM (usada, total, uso e barra) saem dos textos já formatados.
    private void Atualizar(OverlayViewModel vm)
    {
        var ms = TecTextos.MsSemUnidade(vm.FrameTime);
        MsQuadro.Text = ms == "-" ? "-" : ms + " MS";
        Resolucao.IsVisible = !string.IsNullOrWhiteSpace(vm.Resolution);

        double fracao = TecTextos.VramFracao(vm);
        VramUsada.Text = LoteBTextos.Com(vm.Vram, " " + TecTextos.UnidadeVram(vm.VramUnit));
        var total = MesaNumeros.Total(vm.VramUnit);
        VramTotal.Text = total is { } t ? t.ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " " + TecTextos.UnidadeVram(vm.VramUnit) : "-";
        VramUso.Text = total is not null && MesaNumeros.Ler(vm.Vram) is not null ? Math.Round(fracao * 100).ToString("0") + " %" : "-";
        BarraVram.Value = fracao;
    }
}
