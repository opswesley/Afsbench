using System.Diagnostics;
using System.Globalization;
using AfsBench.Windows.Security;
using Avalonia;
using Avalonia.Media;

namespace AfsBench.App;

internal static class Program
{
    /// <summary>Milissegundos desde que o Windows criou o processo (para registrar o tempo de abertura).</summary>
    public static long MsSinceProcessStart => (long)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;

    public static long MainStartedMs { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        NativeLoadHardening.Apply();
        MainStartedMs = MsSinceProcessStart;

        var ptBr = CultureInfo.GetCultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentCulture = ptBr;
        CultureInfo.DefaultThreadCurrentUICulture = ptBr;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
            .With(new FontManagerOptions { DefaultFamilyName = "Segoe UI" });
}
