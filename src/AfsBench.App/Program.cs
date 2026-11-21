using System.Diagnostics;
using System.Globalization;
using AfsBench.Windows;
using AfsBench.Windows.Security;
using Avalonia;
using Avalonia.Media;

namespace AfsBench.App;

internal static class Program
{
    /// <summary>Milissegundos desde que o Windows criou o processo (para registrar o tempo de abertura).</summary>
    public static long MsSinceProcessStart => (long)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;

    public static long MainStartedMs { get; private set; }

    /// <summary>Trava de instância única; null em testes ou antes do Main.</summary>
    public static SingleInstance? Instance { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        NativeLoadHardening.Apply();
        // Processo do teste de GPU (aberto pelo próprio AfsBench): sem interface e sem a trava de instância única.
        if (args.Length > 0 && args[0] == AfsBench.Windows.Benchmarks.GpuChild.Flag)
            return AfsBench.Windows.Benchmarks.GpuChild.RunChild(args);
        MainStartedMs = MsSinceProcessStart;

        // Um AfsBench só: dois abertos disputam a leitura de FPS e mostram dois overlays.
        Instance = SingleInstance.TryAcquire();
        if (Instance is null)
        {
            SingleInstance.SignalExisting();
            return 0;
        }

        var ptBr = CultureInfo.GetCultureInfo("pt-BR");
        CultureInfo.DefaultThreadCurrentCulture = ptBr;
        CultureInfo.DefaultThreadCurrentUICulture = ptBr;

        var code = BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        Instance.Dispose();
        return code;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
            .With(new FontManagerOptions { DefaultFamilyName = "Segoe UI" });
}
