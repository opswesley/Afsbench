using AfsBench.App.ViewModels;
using Avalonia.Controls;

namespace AfsBench.App.Overlay.Styles;

public partial class CpuDetalheView : UserControl
{
    private readonly LoteBLigacao _ligacao;

    public CpuDetalheView()
    {
        InitializeComponent();
        _ligacao = new LoteBLigacao(this, Atualizar);
    }

    // "18,4 GB · 58 %" com só o que existe.
    private void Atualizar(OverlayViewModel vm)
    {
        var partes = new List<string>(2);
        if (LoteBTextos.Com(vm.Ram, " GB") is var gb && gb != "-") partes.Add(gb);
        if (LoteBTextos.Com(vm.RamPercent, " %") is var pc && pc != "-") partes.Add(pc);
        RamTexto.Text = partes.Count > 0 ? string.Join(" · ", partes) : "-";
    }
}
