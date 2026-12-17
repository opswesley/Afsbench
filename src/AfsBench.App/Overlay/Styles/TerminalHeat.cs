using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AfsBench.App.Overlay.Styles;

/// <summary>Cor do número no Terminal verde conforme a fração (0 a 1): branco, amarelo a partir de 70% e vermelho a partir de 90%.</summary>
public sealed class TerminalHeat : IValueConverter
{
    public static readonly TerminalHeat Instance = new();

    private static readonly IBrush Normal = new ImmutableSolidColorBrush(Color.Parse("#EAFFEF"));
    private static readonly IBrush Quente = new ImmutableSolidColorBrush(Color.Parse("#FFD866"));
    private static readonly IBrush Perigo = new ImmutableSolidColorBrush(Color.Parse("#FF7B72"));

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is double f && double.IsFinite(f) ? (f >= 0.9 ? Perigo : f >= 0.7 ? Quente : Normal) : Normal;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
