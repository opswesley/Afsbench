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
/// altura deles e o histórico do teste escolhido fica com o resto (rolando dentro do cartão). Em tela baixa (1366) a
/// página inteira rola e o herói fica mais estreito.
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
        HistoryScroll.MaxHeight = cabe ? double.PositiveInfinity : HistoryMaxScroll;
    }
}
