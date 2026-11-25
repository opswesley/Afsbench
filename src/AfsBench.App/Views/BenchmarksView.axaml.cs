using System.ComponentModel;
using AfsBench.App.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;

namespace AfsBench.App.Views;

/// <summary>
/// Benchmarks. Em tela alta (1920x1040) a página tem exatamente a altura visível: não rola, os testes ficam com a
/// altura deles e o histórico do teste escolhido fica com o resto. Dentro do histórico, a lista fica com a altura dela
/// e o gráfico da evolução com a sobra; com muitas vezes, o gráfico some e a lista rola dentro do cartão. Em tela
/// baixa (1366) a página inteira rola e o herói fica mais estreito.
/// </summary>
public partial class BenchmarksView : UserControl
{
    /// <summary>
    /// Altura mínima da página para caber sem rolar: a faixa de cima, o cabeçalho da peça, os 4 testes do processador
    /// (o que tem mais linhas) e o histórico com pelo menos 120. Em 1920x1040 o programa dá 843 à página e uns 790 com
    /// o aviso de administrador aberto: os dois cabem.
    /// </summary>
    internal const double FitFrom = 720;

    /// <summary>Abaixo desta largura da página o herói fica com 440 em vez de 600.</summary>
    internal const double WideFrom = 1700;

    /// <summary>Fora do modo sem rolar, o histórico rola dentro desta altura.</summary>
    internal const double HistoryMaxScroll = 260;

    /// <summary>Altura mínima do gráfico do histórico: com menos que isso, ele some e a lista fica com tudo.</summary>
    internal const double ChartMin = 72;

    /// <summary>Altura do gráfico quando a página rola (1366).</summary>
    internal const double ChartScrolling = 150;

    private BenchmarksViewModel? vm;

    public BenchmarksView()
    {
        InitializeComponent();
        Scroll.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                Ajustar();
        };
        RowList.AddHandler(TappedEvent, AoTocarLinha);
        HistoryGrid.SizeChanged += (_, _) => Historico();
        HistoryContent.SizeChanged += (_, _) => Historico();
        ActualThemeVariantChanged += (_, _) => Cor();
    }

    /// <summary>A página tem a altura da janela (não rola). Existe para os testes.</summary>
    internal bool FitsHeight { get; private set; }

    /// <summary>A tela está escutando o ViewModel (só enquanto aberta). Existe para os testes.</summary>
    internal bool Listening => vm is not null;

    /// <summary>A largura do herói agora. Existe para os testes.</summary>
    internal double HeroWidth => Main.ColumnDefinitions[0].Width.Value;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
            Escutar(DataContext as BenchmarksViewModel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Escutar(DataContext as BenchmarksViewModel);
        vm?.RefreshParts();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Escutar(null);
        base.OnDetachedFromVisualTree(e);
    }

    // Só escuta o ViewModel enquanto a tela está aberta, para ele (que vive o programa todo) não prender a tela.
    private void Escutar(BenchmarksViewModel? novo)
    {
        if (vm is not null)
            vm.PropertyChanged -= AoMudar;
        vm = novo;
        if (vm is not null)
            vm.PropertyChanged += AoMudar;
        Cor();
        Ajustar();
    }

    private void AoMudar(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(BenchmarksViewModel.SelectedPart))
            Cor();
    }

    // Clicar numa linha (fora dos botões) mostra o histórico dela.
    private void AoTocarLinha(object? sender, TappedEventArgs e)
    {
        if (vm is null || e.Source is not Visual origem)
            return;
        if (origem.FindAncestorOfType<Button>(includeSelf: true) is not null || origem.FindAncestorOfType<TextBox>(includeSelf: true) is not null)
            return;
        var linha = origem.FindAncestorOfType<Border>(includeSelf: true);
        while (linha is not null && !linha.Classes.Contains("row"))
            linha = linha.FindAncestorOfType<Border>();
        if (linha?.DataContext is BenchmarkRow row)
            vm.SelectCommand.Execute(row);
    }

    // A cor da peça escolhida (as linhas, a barra e o brilho do herói usam Bench.Accent).
    private void Cor()
    {
        var chave = vm?.SelectedPart?.AccentKey ?? "Afs.Cpu";
        if (!this.TryFindResource(chave, ActualThemeVariant, out var achado) || achado is not ISolidColorBrush pincel)
            return;
        Resources["Bench.Accent"] = pincel;
        // Brilho redondo atrás da peça: 24% da cor no meio, sumindo até 68% (o radial-gradient do modelo).
        var fundo = this.TryFindResource("Afs.Card", ActualThemeVariant, out var card) && card is ISolidColorBrush c ? c.Color : Colors.Transparent;
        var meio = Misturar(pincel.Color, fundo, 0.24);
        Glow.Background = new ImmutableRadialGradientBrush(
            [new ImmutableGradientStop(0, meio), new ImmutableGradientStop(0.68, fundo)],
            center: new RelativePoint(0.5, 0.32, RelativeUnit.Relative),
            radiusX: new RelativeScalar(0.75, RelativeUnit.Relative), radiusY: new RelativeScalar(0.6, RelativeUnit.Relative));
    }

    private static Color Misturar(Color a, Color b, double t) => Color.FromArgb(255,
        (byte)(a.R * t + b.R * (1 - t)), (byte)(a.G * t + b.G * (1 - t)), (byte)(a.B * t + b.B * (1 - t)));

    private void Ajustar()
    {
        var largura = Scroll.Viewport.Width;
        var heroi = largura > 0 && largura < WideFrom ? 440 : 600;
        if (Math.Abs(Main.ColumnDefinitions[0].Width.Value - heroi) > 0.5)
            Main.ColumnDefinitions[0].Width = new GridLength(heroi);

        var altura = Math.Max(0, Scroll.Viewport.Height - Root.Margin.Top - Root.Margin.Bottom);
        var cabe = altura >= FitFrom;
        if (cabe != FitsHeight || (cabe && Math.Abs(Root.Height - altura) > 0.5))
        {
            FitsHeight = cabe;
            Root.Height = cabe ? altura : double.NaN;
        }
        Root.MinHeight = cabe ? 0 : altura;
        Historico();
    }

    /// <summary>O gráfico está na tela. Existe para os testes.</summary>
    internal bool ShowsChart => ChartBox.IsVisible;

    // A lista do histórico fica com a altura dela; o gráfico, com a sobra (no mínimo ChartMin). Sem sobra, o gráfico
    // some e a lista rola dentro do cartão.
    //
    // Sem lugar para o gráfico (o processador tem 4 linhas e 4 vezes no histórico), a sobra não fica vazia embaixo da
    // lista: vai para as linhas dos testes, que crescem por igual até RowMax (o "flex: 1; max-height: 150px" do modelo).
    private void Historico()
    {
        if (!FitsHeight)
        {
            SetIfChanged(HistoryScroll, MaxHeightProperty, HistoryMaxScroll);
            SetIfChanged(ChartBox, HeightProperty, ChartScrolling);
            ChartBox.IsVisible = true;
            Linhas(0);
            return;
        }
        SetIfChanged(ChartBox, HeightProperty, double.NaN);
        var livre = HistoryGrid.Bounds.Height - HistoryHead.Bounds.Height - HistoryGrid.RowSpacing;
        if (livre <= 0)
            return;
        var linhas = Math.Max(1, vm?.SelectedPart?.Rows.Count ?? 1);
        // A sobra de agora mais o que as linhas já ganharam: é o que daria para o gráfico.
        var sobra = livre - HistoryContent.Bounds.Height - HistoryGrid.RowSpacing;
        var cabeGrafico = sobra + rowGrowth >= ChartMin;
        ChartBox.IsVisible = cabeGrafico;
        SetIfChanged(HistoryScroll, MaxHeightProperty, cabeGrafico ? double.PositiveInfinity : livre);
        Linhas(cabeGrafico ? 0 : Math.Max(0, rowExtra + sobra / linhas));
    }

    /// <summary>Quanto cada linha de teste cresceu além da altura dela. Existe para os testes.</summary>
    internal double RowExtra => rowExtra;

    /// <summary>Altura máxima de uma linha de teste (como no modelo).</summary>
    internal const double RowMax = 150;

    private double rowExtra;

    // Quanto as linhas cresceram ao todo (cada uma para no RowMax): é o que elas devolvem se o gráfico voltar.
    private double rowGrowth;

    private void Linhas(double extra)
    {
        rowExtra = extra;
        rowGrowth = 0;
        foreach (var b in RowList.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("row")))
        {
            var natural = Math.Max(RowMinHeight, (b.Child?.DesiredSize.Height ?? 0) + b.Padding.Top + b.Padding.Bottom);
            var altura = extra <= 0 ? natural : Math.Max(natural, Math.Min(RowMax, natural + extra));
            rowGrowth += altura - natural;
            SetIfChanged(b, MinHeightProperty, extra <= 0 ? RowMinHeight : altura);
        }
    }

    /// <summary>Altura mínima de uma linha de teste (o estilo Border.row).</summary>
    private const double RowMinHeight = 92;

    private static void SetIfChanged(Control c, StyledProperty<double> p, double v)
    {
        var atual = c.GetValue(p);
        if (!(atual.Equals(v) || Math.Abs(atual - v) < 0.5))
            c.SetValue(p, v);
    }
}
