using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>
/// Barrinha de nível da Mesa de benchmark: trilho escuro e preenchimento azul para verde; passando de WarnAt
/// o preenchimento vira amarelo para vermelho (como no desenho aprovado). Barata: só dois retângulos.
/// </summary>
public sealed class MesaBar : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<MesaBar, double>(nameof(Value));
    public static readonly StyledProperty<double> WarnAtProperty = AvaloniaProperty.Register<MesaBar, double>(nameof(WarnAt), 2);

    private static readonly IBrush Trilho = new ImmutableSolidColorBrush(Color.Parse("#26304F"));
    // Gradientes por instância: pincel mutável é preso à thread da tela que o criou.
    private readonly IBrush normal = Gradiente("#4DABF7", "#69DB7C");
    private readonly IBrush alerta = Gradiente("#FFD43B", "#FF6B6B");

    static MesaBar() => AffectsRender<MesaBar>(ValueProperty, WarnAtProperty);

    /// <summary>Fração de 0 a 1.</summary>
    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    /// <summary>A partir de que fração a barra vira de alerta (2 = nunca).</summary>
    public double WarnAt { get => GetValue(WarnAtProperty); set => SetValue(WarnAtProperty, value); }

    private static LinearGradientBrush Gradiente(string de, string ate) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops = [new GradientStop(Color.Parse(de), 0), new GradientStop(Color.Parse(ate), 1)],
    };

    public override void Render(DrawingContext context)
    {
        double raio = Bounds.Height / 2;
        context.DrawRectangle(Trilho, null, new Rect(Bounds.Size), raio, raio);
        double v = double.IsFinite(Value) ? Math.Clamp(Value, 0, 1) : 0;
        double w = v * Bounds.Width;
        if (w < 1) return;
        context.DrawRectangle(v >= WarnAt ? alerta : normal, null, new Rect(0, 0, w, Bounds.Height), raio, raio);
    }
}

/// <summary>Leitura dos números já formatados do OverlayViewModel (vírgula do pt-BR) para os modelos em lista.</summary>
internal static class MesaNumeros
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>
    /// Chama atualizar agora e a cada mudança do OverlayViewModel da tela (e quando ela troca de modelo).
    /// Serve para as frações que o modelo calcula a partir dos textos já formatados.
    /// </summary>
    public static void Ligar(UserControl tela, Action<ViewModels.OverlayViewModel> atualizar)
    {
        ViewModels.OverlayViewModel? atual = null;
        void Mudou(object? s, System.ComponentModel.PropertyChangedEventArgs e) => atualizar((ViewModels.OverlayViewModel)s!);
        tela.DataContextChanged += (_, _) =>
        {
            if (atual is not null) atual.PropertyChanged -= Mudou;
            atual = tela.DataContext as ViewModels.OverlayViewModel;
            if (atual is null) return;
            atual.PropertyChanged += Mudou;
            atualizar(atual);
        };
        // Sai da lista de quem escuta quando a tela sai da árvore, para um modelo de vida longa não prender telas soltas.
        tela.DetachedFromVisualTree += (_, _) =>
        {
            if (atual is not null) atual.PropertyChanged -= Mudou;
            atual = null;
        };
        tela.AttachedToVisualTree += (_, _) =>
        {
            if (atual is not null || tela.DataContext is not ViewModels.OverlayViewModel vm) return;
            atual = vm;
            vm.PropertyChanged += Mudou;
            atualizar(vm);
        };
    }

    /// <summary>"5,1" vira 5.1; "-" ou vazio vira null.</summary>
    public static double? Ler(string? texto) =>
        texto is { Length: > 0 } && double.TryParse(texto.Trim().TrimEnd('%'), NumberStyles.Float, PtBr, out var v) && double.IsFinite(v) ? v : null;

    /// <summary>Valor dividido pelo teto, preso entre 0 e 1; sem leitura vira 0.</summary>
    public static double Fracao(string? texto, double teto) =>
        Ler(texto) is { } v && teto > 0 ? Math.Clamp(v / teto, 0, 1) : 0;

    /// <summary>Total de VRAM tirado de " / 8 GB"; sem total vira null.</summary>
    public static double? Total(string? unidade) =>
        unidade is not null && Regex.Match(unidade, @"/\s*([\d,\.]+)") is { Success: true } m ? Ler(m.Groups[1].Value) : null;

    /// <summary>Ventoinha: "1450" é rpm (teto 3000), "62%" já é percentual, "PARADA" e "-" viram 0.</summary>
    public static double Ventoinha(string? texto) =>
        texto is { Length: > 0 } && texto.EndsWith('%') ? Fracao(texto, 100) : Fracao(texto, 3000);
}
