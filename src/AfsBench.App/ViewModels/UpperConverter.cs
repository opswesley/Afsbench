using System.Globalization;
using Avalonia.Data.Converters;

namespace AfsBench.App.ViewModels;

/// <summary>Títulos pequenos de seção em maiúsculas (estilo dos rótulos do tema).</summary>
public sealed class UpperConverter : IValueConverter
{
    public static readonly UpperConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString()?.ToUpper(CultureInfo.GetCultureInfo("pt-BR"));

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
