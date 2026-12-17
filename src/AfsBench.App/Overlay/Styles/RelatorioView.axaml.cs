using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class RelatorioView : UserControl
{
    public RelatorioView()
    {
        InitializeComponent();
        _ = new LoteBLigacao(this, vm =>
        {
            bool temRes = !string.IsNullOrWhiteSpace(vm.Resolution);
            ResolucaoTxt.Text = vm.Resolution;
            LinhaResolucao.IsVisible = temRes;
            // A seção SISTEMA some inteira quando não há resolução nem configuração gráfica.
            SecaoSistema.IsVisible = temRes || !string.IsNullOrWhiteSpace(vm.GraphicsNote);
            // O cabeçalho (e a linha tracejada) só existem se o nome ou o logo estiverem à mostra.
            bool cabecalho = LoteBTextos.TemNome(vm) || vm.ShowLogo;
            Cabecalho.IsVisible = cabecalho;
            LinhaCabecalho.IsVisible = cabecalho;
        });
    }
}
