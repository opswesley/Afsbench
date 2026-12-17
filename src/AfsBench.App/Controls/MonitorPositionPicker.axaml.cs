using AfsBench.Core.Settings;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;

namespace AfsBench.App.Controls;

/// <summary>
/// Escolha da posição do overlay num monitor desenhado, com 8 pontos (4 cantos, topo, base, meio esquerdo e meio
/// direito; o centro não existe, cobriria o jogo). Clique, ou setas para andar e Espaço/Enter para escolher.
/// O ponto escolhido fica na cor de destaque; a legenda embaixo diz o nome da posição.
/// </summary>
public partial class MonitorPositionPicker : UserControl
{
    public static readonly StyledProperty<OverlayCorner> ValueProperty =
        AvaloniaProperty.Register<MonitorPositionPicker, OverlayCorner>(nameof(Value), OverlayCorner.SuperiorDireito, defaultBindingMode: BindingMode.TwoWay);

    private const double Lado = 26, TelaX = 14, TelaY = 8, TelaL = 192, TelaA = 108, Folga = 8;

    /// <summary>As 8 posições, na ordem em que aparecem (de cima para baixo, da esquerda para a direita), com o nome.</summary>
    public static IReadOnlyList<(OverlayCorner Corner, string Name)> All { get; } =
    [
        (OverlayCorner.SuperiorEsquerdo, "Canto superior esquerdo"), (OverlayCorner.TopoCentro, "Topo, no centro"),
        (OverlayCorner.SuperiorDireito, "Canto superior direito"),
        (OverlayCorner.MeioEsquerdo, "Meio, na esquerda"), (OverlayCorner.MeioDireito, "Meio, na direita"),
        (OverlayCorner.InferiorEsquerdo, "Canto inferior esquerdo"), (OverlayCorner.BaseCentro, "Embaixo, no centro"),
        (OverlayCorner.InferiorDireito, "Canto inferior direito"),
    ];

    private readonly Border[] pontos = new Border[All.Count];
    private int foco;

    public MonitorPositionPicker()
    {
        InitializeComponent();
        var palco = this.FindControl<Canvas>("Pontos")!;
        for (var i = 0; i < All.Count; i++)
        {
            var (corner, nome) = All[i];
            var (x, y) = Onde(corner);
            var ponto = new Border { Classes = { "ponto" }, Tag = corner, Child = Glifo(corner) };
            ToolTip.SetTip(ponto, nome);
            Canvas.SetLeft(ponto, x);
            Canvas.SetTop(ponto, y);
            var indice = i;
            ponto.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(ponto).Properties.IsLeftButtonPressed)
                    return;
                foco = indice;
                Value = corner;
                Focus();
                Atualizar();
                e.Handled = true;
            };
            pontos[i] = ponto;
            palco.Children.Add(ponto);
        }
        GotFocus += (_, _) => Atualizar();
        LostFocus += (_, _) => Atualizar();
        Atualizar();
    }

    public OverlayCorner Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

    /// <summary>Os 8 pontos desenhados (existe para os testes).</summary>
    public IReadOnlyList<Border> Spots => pontos;

    /// <summary>Nome em português de uma posição.</summary>
    public static string NameOf(OverlayCorner corner) => All.FirstOrDefault(a => a.Corner == corner).Name ?? "";

    static MonitorPositionPicker()
    {
        ValueProperty.Changed.AddClassHandler<MonitorPositionPicker>((p, _) =>
        {
            p.foco = Math.Max(0, IndexOf(p.Value));
            p.Atualizar();
        });
    }

    private static int IndexOf(OverlayCorner c)
    {
        for (var i = 0; i < All.Count; i++)
            if (All[i].Corner == c)
                return i;
        return -1;
    }

    /// <summary>Canto superior esquerdo do ponto dentro do controle.</summary>
    private static (double X, double Y) Onde(OverlayCorner c)
    {
        var esq = TelaX + Folga;
        var dir = TelaX + TelaL - Folga - Lado;
        var cen = TelaX + (TelaL - Lado) / 2;
        var topo = TelaY + Folga;
        var base_ = TelaY + TelaA - Folga - Lado;
        var meio = TelaY + (TelaA - Lado) / 2;
        return c switch
        {
            OverlayCorner.SuperiorEsquerdo => (esq, topo),
            OverlayCorner.SuperiorDireito => (dir, topo),
            OverlayCorner.InferiorEsquerdo => (esq, base_),
            OverlayCorner.InferiorDireito => (dir, base_),
            OverlayCorner.TopoCentro => (cen, topo),
            OverlayCorner.BaseCentro => (cen, base_),
            OverlayCorner.MeioEsquerdo => (esq, meio),
            _ => (dir, meio),
        };
    }

    /// <summary>Dois tracinhos que lembram o overlay, encostados no lado onde ele ficaria.</summary>
    private static StackPanel Glifo(OverlayCorner c)
    {
        var lado = c switch
        {
            OverlayCorner.SuperiorEsquerdo or OverlayCorner.InferiorEsquerdo or OverlayCorner.MeioEsquerdo => HorizontalAlignment.Left,
            OverlayCorner.SuperiorDireito or OverlayCorner.InferiorDireito or OverlayCorner.MeioDireito => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center,
        };
        var painel = new StackPanel { Spacing = 3, Width = 14, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        painel.Children.Add(new Border { Width = 14, HorizontalAlignment = lado });
        painel.Children.Add(new Border { Width = 9, HorizontalAlignment = lado });
        return painel;
    }

    private void Atualizar()
    {
        for (var i = 0; i < pontos.Length; i++)
        {
            pontos[i].Classes.Set("sel", All[i].Corner == Value);
            pontos[i].Classes.Set("foco", IsKeyboardFocusWithin && i == foco);
        }
        this.FindControl<TextBlock>("Legenda")!.Text = NameOf(Value);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        switch (e.Key)
        {
            case Key.Space or Key.Enter:
                Value = All[foco].Corner;
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down:
                foco = Vizinho(foco, e.Key);
                break;
            default:
                return;
        }
        Atualizar();
        e.Handled = true;
    }

    /// <summary>O ponto mais perto na direção da seta; se não houver nenhum nessa direção, fica onde está.</summary>
    private static int Vizinho(int de, Key seta)
    {
        var (x0, y0) = Onde(All[de].Corner);
        var melhor = de;
        var menor = double.MaxValue;
        for (var i = 0; i < All.Count; i++)
        {
            if (i == de)
                continue;
            var (x, y) = Onde(All[i].Corner);
            double dx = x - x0, dy = y - y0;
            // Precisa estar na direção da seta; o desvio para o lado pesa o dobro, para a seta seguir a fileira.
            var (eixo, lado) = seta switch
            {
                Key.Left => (-dx, dy), Key.Right => (dx, dy), Key.Up => (-dy, dx), _ => (dy, dx),
            };
            if (eixo <= 1)
                continue;
            var custo = eixo + 2 * Math.Abs(lado);
            if (custo < menor)
            {
                menor = custo;
                melhor = i;
            }
        }
        return melhor;
    }
}
