using System.Globalization;
using Avalonia.Data.Converters;

namespace AfsBench.App.ViewModels;

/// <summary>Liga a cor da comparação de benchmark ("Melhor", "Pior", "Igual") a uma classe de estilo.</summary>
public sealed class ChangeIs(string kind) : IValueConverter
{
    public static readonly ChangeIs Melhor = new("Melhor");
    public static readonly ChangeIs Pior = new("Pior");
    public static readonly ChangeIs Igual = new("Igual");

    // Mesma ideia para a saúde do PC (nível em texto).
    public static readonly ChangeIs Atencao = new("Atencao");
    public static readonly ChangeIs Problema = new("Problema");
    public static readonly ChangeIs SemDado = new("SemDado");
    public static readonly ChangeIs Ruim = new("Ruim");

    // Tempo de resposta do DNS.
    public static readonly ChangeIs Rapido = new("Rapido");
    public static readonly ChangeIs Medio = new("Medio");
    public static readonly ChangeIs Lento = new("Lento");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value as string == kind;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
