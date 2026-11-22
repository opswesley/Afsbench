using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace AfsBench.App.Controls;

/// <summary>
/// Quadro de leitura (igual ao .qt / .q dos modelos): ícone colorido e título, número grande com unidade,
/// linha do último minuto opcional e um rodapé livre (régua ou botões). Sem leitura (Value nulo) mostra
/// "sem leitura" apagado em itálico, em vez de 0.
/// </summary>
public class Tile : TemplatedControl
{
    public static readonly StyledProperty<string?> IconKeyProperty = AvaloniaProperty.Register<Tile, string?>(nameof(IconKey));
    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<Tile, IBrush?>(nameof(Accent));
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<Tile, string?>(nameof(Title));
    public static readonly StyledProperty<string?> ValueProperty = AvaloniaProperty.Register<Tile, string?>(nameof(Value));
    public static readonly StyledProperty<string?> UnitProperty = AvaloniaProperty.Register<Tile, string?>(nameof(Unit));
    public static readonly StyledProperty<string?> SubProperty = AvaloniaProperty.Register<Tile, string?>(nameof(Sub));
    public static readonly StyledProperty<IReadOnlyList<double?>?> SparkProperty =
        AvaloniaProperty.Register<Tile, IReadOnlyList<double?>?>(nameof(Spark));
    public static readonly StyledProperty<double> SparkMinProperty = AvaloniaProperty.Register<Tile, double>(nameof(SparkMin), 0);
    public static readonly StyledProperty<double> SparkMaxProperty = AvaloniaProperty.Register<Tile, double>(nameof(SparkMax), 100);
    public static readonly StyledProperty<object?> FooterProperty = AvaloniaProperty.Register<Tile, object?>(nameof(Footer));
    // Ícone já resolvido (o recurso Icon.<chave>), para o template desenhar com um Path.
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<Tile, Geometry?>(nameof(Icon));

    public string? IconKey { get => GetValue(IconKeyProperty); set => SetValue(IconKeyProperty, value); }
    public IBrush? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string? Unit { get => GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public string? Sub { get => GetValue(SubProperty); set => SetValue(SubProperty, value); }
    public IReadOnlyList<double?>? Spark { get => GetValue(SparkProperty); set => SetValue(SparkProperty, value); }
    public double SparkMin { get => GetValue(SparkMinProperty); set => SetValue(SparkMinProperty, value); }
    public double SparkMax { get => GetValue(SparkMaxProperty); set => SetValue(SparkMaxProperty, value); }
    public object? Footer { get => GetValue(FooterProperty); set => SetValue(FooterProperty, value); }
    public Geometry? Icon { get => GetValue(IconProperty); private set => SetValue(IconProperty, value); }

    static Tile()
    {
        IconKeyProperty.Changed.AddClassHandler<Tile>((t, _) => t.ResolverIcone());
        ValueProperty.Changed.AddClassHandler<Tile>((t, _) => t.AtualizarClasses());
        SparkProperty.Changed.AddClassHandler<Tile>((t, _) => t.AtualizarClasses());
    }

    public Tile() => AtualizarClasses();

    protected override void OnAttachedToLogicalTree(LogicalTreeAttachmentEventArgs e)
    {
        base.OnAttachedToLogicalTree(e);
        ResolverIcone();
    }

    private void ResolverIcone()
    {
        Icon = null;
        if (string.IsNullOrEmpty(IconKey)) return;
        if (this.TryFindResource("Icon." + IconKey, ActualThemeVariant, out var r) && r is Geometry g) Icon = g;
    }

    private void AtualizarClasses()
    {
        PseudoClasses.Set(":semleitura", Value is null);
        PseudoClasses.Set(":comspark", Spark is not null);
    }
}
