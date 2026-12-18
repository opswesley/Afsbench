using System.Globalization;
using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class AnalisadorQuadrosView : UserControl
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private readonly LoteBLigacao _ligacao;

    public AnalisadorQuadrosView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // Estatísticas em ms, ms dos percentis e a escala do eixo (teto em múltiplo de 4 ms) saem dos textos e dos quadros.
    private void Atualizar(OverlayViewModel vm)
    {
        var atual = TecTextos.MsSemUnidade(vm.FrameTime);
        MsAtual.Text = atual;
        EstAtual.Text = atual;
        EstMedio.Text = TecTextos.Ms(vm.Average);
        EstMenor.Text = TecTextos.Ms(vm.Max);
        EstMaior.Text = TecTextos.Ms(vm.Min);
        MsLow.Text = TecTextos.Ms(vm.Low) is var a && a != "-" ? a + " ms" : "-";
        MsPonto.Text = TecTextos.Ms(vm.PointOneLow) is var b && b != "-" ? b + " ms" : "-";

        double teto = TecTextos.TetoEixo(vm.FrameTimes);
        Grafico.Maximo = teto;
        Eixo4.Text = teto.ToString("0.#", PtBr) + " ms";
        Eixo3.Text = (teto * 0.75).ToString("0.#", PtBr);
        Eixo2.Text = (teto * 0.5).ToString("0.#", PtBr);
        Eixo1.Text = (teto * 0.25).ToString("0.#", PtBr);
    }
}
