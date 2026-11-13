using System.Globalization;

namespace AfsBench.Core.Formatting;

public static class Units
{
    public const string NoReading = "sem leitura";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static string Format(double? value, string unit, int decimals = 0)
    {
        if (value is not { } v || double.IsNaN(v) || double.IsInfinity(v))
            return NoReading;

        var number = v.ToString("F" + decimals, PtBr);
        return unit is "%" or "" ? number + unit : $"{number} {unit}";
    }

    public static string FormatBytes(long? bytes)
    {
        if (bytes is not { } b)
            return NoReading;

        const double kib = 1024;
        string[] suffixes = ["B", "KB", "MB", "GB", "TB"];
        double size = b;
        var i = 0;
        while (size >= kib && i < suffixes.Length - 1)
        {
            size /= kib;
            i++;
        }

        // Valores inteiros saem sem casa decimal ("16 GB"); os demais com uma ("1,8 TB").
        var decimals = Math.Abs(size - Math.Round(size)) < 0.05 ? 0 : 1;
        return Format(size, suffixes[i], decimals);
    }
}
