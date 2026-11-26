using AfsBench.App.ViewModels;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace AfsBench.App.Views;

/// <summary>
/// Jogos > FPS esperado. Nas capas, a largura de cada uma é calculada para as colunas dividirem a largura toda (sem
/// sobra à direita), como na Biblioteca.
/// </summary>
public partial class EstimateView : UserControl
{
    /// <summary>Largura mínima de uma capa (com o vão): 6 colunas em 1920, 3 em 1366.</summary>
    internal const double CoverMin = 205;
    /// <summary>Vão entre as capas (a grade tem esse tanto de margem negativa à direita).</summary>
    private const double Gap = 14;

    public EstimateView()
    {
        InitializeComponent();
        Capas.SizeChanged += (_, e) => AjustarGrade(e.NewSize.Width);
        Capas.LayoutUpdated += (_, _) => AjustarGrade(Capas.Bounds.Width);
    }

    /// <summary>Colunas nas capas agora (existe para os testes).</summary>
    internal int Colunas { get; private set; }

    private void AjustarGrade(double largura)
    {
        if (largura <= 0 || Capas.GetVisualDescendants().OfType<WrapPanel>().FirstOrDefault() is not { } painel)
            return;
        // A largura inclui os 14 da margem negativa: cada coluna ocupa CoverMin + vão.
        var colunas = Math.Max(2, (int)(largura / (CoverMin + Gap)));
        var item = Math.Floor(largura / colunas * 10) / 10;
        var altura = Math.Round((item - Gap) * 1.5 + Gap, 1);
        Colunas = colunas;
        if (double.IsNaN(painel.ItemWidth) || Math.Abs(painel.ItemWidth - item) > 0.05 || Math.Abs(painel.ItemHeight - altura) > 0.05)
        {
            painel.ItemWidth = item;
            painel.ItemHeight = altura;
        }
    }
}
