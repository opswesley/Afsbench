using System.Globalization;
using AfsBench.Windows.Security;
using Avalonia;

namespace AfsBench.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        NativeLoadHardening.Apply();

        var ptBr = CultureInfo.GetCultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentCulture = ptBr;
        CultureInfo.DefaultThreadCurrentUICulture = ptBr;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont();
}
