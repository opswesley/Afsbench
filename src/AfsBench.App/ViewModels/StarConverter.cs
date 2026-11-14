using System.Globalization;
using Avalonia.Data.Converters;

namespace AfsBench.App.ViewModels;

/// <summary>Favorito: estrela cheia; senão, estrela vazia.</summary>
public sealed class StarConverter : IValueConverter
{
    public static StarConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is true ? "★" : "☆";

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Modelo escolhido: borda roxa; senão, borda apagada.</summary>
public sealed class SelectedBorder : IValueConverter
{
    public static SelectedBorder Instance { get; } = new();

    private static readonly Avalonia.Media.IBrush On = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#B06BFF"));
    private static readonly Avalonia.Media.IBrush Off = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1FFFFFFF"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is true ? On : Off;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
