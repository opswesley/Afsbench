using System.Globalization;
using Avalonia.Data.Converters;

namespace AfsBench.App.ViewModels;

/// <summary>Liga a cor (classe de estilo) de um texto ou medidor à faixa de temperatura.</summary>
public sealed class ZoneIs(Zone zone) : IValueConverter
{
    public static readonly ZoneIs Ok = new(Zone.Ok);
    public static readonly ZoneIs Alerta = new(Zone.Alerta);
    public static readonly ZoneIs Perigo = new(Zone.Perigo);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is Zone z && z == zone;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
