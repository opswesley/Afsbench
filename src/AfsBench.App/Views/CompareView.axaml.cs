using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;

namespace AfsBench.App.Views;

/// <summary>
/// Resultados. Em tela alta (1920x1040) a página tem exatamente a altura visível: a faixa de cima e as duas situações
/// ficam com a altura delas e a tabela com o resto; as linhas crescem um pouco para a tabela encher o cartão (sem
/// faixa vazia) e, se forem muitas, a tabela rola dentro do cartão. Em tela estreita (1366) a tabela vira uma coluna
/// só e a página inteira rola.
/// </summary>
public partial class CompareView : UserControl
{
    /// <summary>
    /// Altura mínima da página para caber sem rolar: faixa de cima (54), situações (~125), os espaços e pelo menos uns
    /// 400 para a tabela. Em 1920x1040 o programa dá 843 à página e uns 790 com o aviso de administrador aberto.
    /// </summary>
    internal const double FitFrom = 620;

    /// <summary>Abaixo desta largura da página a tabela fica numa coluna só (as linhas precisam de ~700).</summary>
    internal const double WideFrom = 1500;

    /// <summary>Altura das linhas: a do modelo, a menor (com o aviso aberto) e a maior (enchendo o cartão).</summary>
    internal const double RowBase = 52, RowTight = 46, RowMax = 64;

    public CompareView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        TableScroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Linhas();
        };
        LeftCol.SizeChanged += (_, _) => Linhas();
        RightCol.SizeChanged += (_, _) => Linhas();
        LeftCard.SizeChanged += (_, _) => Nomes();
        RightCard.SizeChanged += (_, _) => Nomes();
        LeftTag.SizeChanged += (_, _) => Nomes();
        RightTag.SizeChanged += (_, _) => Nomes();
        // Escolheu na lista: fecha a lista.
        LeftPick.SelectionChanged += (_, _) => LeftCard.Flyout?.Hide();
        RightPick.SelectionChanged += (_, _) => RightCard.Flyout?.Hide();
    }

    /// <summary>A página tem a altura da janela (não rola). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    /// <summary>A tabela está em duas colunas. Existe para os testes.</summary>
    internal bool IsWide { get; private set; } = true;

    /// <summary>A altura mínima das linhas agora. Existe para os testes.</summary>
    internal double RowMin { get; private set; } = RowBase;

    private CompareViewModel? Vm => DataContext as CompareViewModel;

    private void Ajustar()
    {
        var largura = Scroll.Viewport.Width;
        var largo = largura <= 0 || largura >= WideFrom;
        if (largo != IsWide)
        {
            IsWide = largo;
            Cols.ColumnDefinitions = largo ? new ColumnDefinitions("*,22,*") : new ColumnDefinitions("*");
            Grid.SetColumn(RightCol, largo ? 2 : 0);
            Grid.SetRow(RightCol, largo ? 0 : 1);
            RightCol.Margin = largo ? default : new Thickness(0, 14, 0, 0);
        }

        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        var cabe = altura >= FitFrom;
        if (cabe != FitsHeight || (cabe && Math.Abs(Root.Height - altura) > 0.5))
        {
            FitsHeight = cabe;
            Root.Height = cabe ? altura : double.NaN;
        }
        Root.MinHeight = cabe ? 0 : altura;
        Linhas();
        Nomes();
    }

    // As linhas crescem (ou encolhem) por igual para a coluna mais alta da tabela caber no cartão.
    private void Linhas()
    {
        var alvo = RowBase;
        var vm = Vm;
        var visivel = TableScroll.Viewport.Height;
        if (FitsHeight && vm is not null && visivel > 0)
        {
            static int Conta(IEnumerable<CompareGroup> g) => g.Sum(x => x.Lines.Count);
            var colunas = IsWide
                ? new[] { (LeftCol.Bounds.Height, Conta(vm.LeftGroups)), (RightCol.Bounds.Height, Conta(vm.RightGroups)) }
                : [(LeftCol.Bounds.Height + RightCol.Bounds.Height + RightCol.Margin.Top, Conta(vm.Groups))];
            var melhor = RowMax;
            foreach (var (alto, linhas) in colunas)
            {
                if (linhas == 0 || alto <= 0)
                    continue;
                var semSobra = alto - linhas * (RowMin - RowTight);
                melhor = Math.Min(melhor, RowTight + (visivel - semSobra) / linhas);
            }
            alvo = Math.Clamp(Math.Floor(melhor), RowTight, RowMax);
        }
        if (Math.Abs(alvo - RowMin) > 0.5)
        {
            RowMin = alvo;
            Resources["Cmp.RowMin"] = alvo;
        }
    }

    // O nome grande da situação fica com o que sobra da linha depois da etiqueta e do "clique para trocar".
    private void Nomes()
    {
        static void Um(Button card, Grid head, TextBlock nome, Border tag)
        {
            var dica = head.Children[^1];
            var resto = card.Bounds.Width - card.Padding.Left - card.Padding.Right - card.BorderThickness.Left
                        - tag.DesiredSize.Width - dica.DesiredSize.Width - head.ColumnSpacing * 3;
            var max = Math.Max(60, Math.Floor(resto));
            if (card.Bounds.Width > 0 && Math.Abs(nome.MaxWidth - max) > 0.5)
                nome.MaxWidth = max;
        }
        Um(LeftCard, LeftHead, LeftNameText, LeftTag);
        Um(RightCard, RightHead, RightNameText, RightTag);
    }
}
