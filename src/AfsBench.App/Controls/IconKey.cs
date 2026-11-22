using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace AfsBench.App.Controls;

/// <summary>
/// Troca o nome de um ícone ("home") pelo desenho dele (o recurso Icon.home de Theme/Icons.axaml), para usar em
/// Path.Data dentro de um modelo de lista. Nome que não existe vira nada (o Path some).
/// </summary>
public sealed class IconKey : IValueConverter
{
    public static readonly IconKey Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string key && Application.Current is { } app
            && app.TryFindResource("Icon." + key, app.ActualThemeVariant, out var r) && r is Geometry g ? g : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
