using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace AfsBench.App.Theme;

/// <summary>
/// Tema claro e escuro sem reabrir o programa: as telas usam as mesmas "tintas" (Afs.*) do dicionário de cores, então
/// basta trocar a cor de cada uma e tudo se pinta de novo na hora. Os controles do Avalonia (caixas, botões) seguem a
/// variante clara ou escura. O overlay do jogo tem cores próprias e não muda.
/// </summary>
public static class ThemeManager
{
    private static readonly Dictionary<string, (string Dark, string Light)> Palette = new()
    {
        ["Afs.Background"] = ("#000000", "#F2F3F7"),
        ["Afs.Panel"] = ("#080808", "#FFFFFF"),
        ["Afs.Surface"] = ("#0E0E0E", "#F7F7FA"),
        ["Afs.Hover"] = ("#181818", "#ECECF2"),
        ["Afs.Line"] = ("#1F1F1F", "#E1E1E8"),
        ["Afs.LineStrong"] = ("#3A3A3A", "#C5C5D0"),
        ["Afs.Text"] = ("#F5F5F5", "#14141A"),
        ["Afs.Muted"] = ("#8C8C8C", "#64646F"),
        ["Afs.Faint"] = ("#4A4A4A", "#A3A3AE"),
        ["Afs.Accent"] = ("#9B6BFF", "#6E3BF0"),
        ["Afs.AccentDeep"] = ("#2A1A4A", "#E7DEFF"),
        ["Afs.Ok"] = ("#9B6BFF", "#6E3BF0"),
        ["Afs.Warning"] = ("#F5A524", "#B25F00"),
        ["Afs.Danger"] = ("#FF4D4F", "#CC2433"),
        ["Afs.OnPrimary"] = ("#000000", "#FFFFFF"),
        ["Afs.PrimaryHover"] = ("#D9D9D9", "#2C2C36"),
    };

    public static bool IsLight(string theme) => theme == "claro";

    public static void Apply(string theme)
    {
        if (Application.Current is not { } app)
            return;
        var light = IsLight(theme);
        foreach (var (key, (dark, lightHex)) in Palette)
            if (app.TryGetResource(key, null, out var r) && r is SolidColorBrush brush)
                brush.Color = Color.Parse(light ? lightHex : dark);
        app.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
    }
}
