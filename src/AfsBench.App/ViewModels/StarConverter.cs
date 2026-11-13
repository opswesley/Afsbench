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
