using Avalonia;
using Avalonia.Controls;

namespace AfsBench.App.Controls;

/// <summary>
/// Linhas empilhadas que nunca passam do tamanho do próprio texto: cada uma tem a altura que pede e, se a área for
/// maior que a soma, a sobra se reparte igual entre elas (o jeito de encher o quadro sem sobrar vazio embaixo). Diferente
/// de uma grade uniforme, uma linha de três frases não é espremida na altura de uma de duas. <see cref="NaturalHeight"/>
/// diz a altura que as linhas pedem, para a tela garantir espaço antes de cortar.
/// </summary>
public class GrowRowsPanel : Panel
{
    /// <summary>A soma das alturas que as linhas pedem (sem a sobra).</summary>
    public double NaturalHeight { get; private set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        double largura = 0, soma = 0;
        foreach (var filho in Children)
        {
            filho.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            largura = Math.Max(largura, filho.DesiredSize.Width);
            soma += filho.DesiredSize.Height;
        }
        NaturalHeight = soma;
        return new Size(largura, soma);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var visiveis = Children.Where(c => c.IsVisible).ToList();
        var sobra = visiveis.Count == 0 ? 0 : Math.Max(0, finalSize.Height - NaturalHeight) / visiveis.Count;
        double y = 0;
        foreach (var filho in visiveis)
        {
            var h = filho.DesiredSize.Height + sobra;
            filho.Arrange(new Rect(0, y, finalSize.Width, h));
            y += h;
        }
        return finalSize;
    }
}
