using System.Diagnostics;
using System.Globalization;
using AfsBench.Core.Updates;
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

        // Abriram o programa no meio da troca de arquivos da atualização: sai na hora (rodando, ele travaria os arquivos).
        // O aviso é de um cmd do Windows, que não prende nada da pasta; o script da troca abre o programa quando terminar.
        if (UpdateInstaller.IsSwapInProgress(AppContext.BaseDirectory, DateTime.UtcNow))
        {
            ShowUpdatingNotice();
            return 0;
        }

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

    private static void ShowUpdatingNotice()
    {
        try
        {
            Process.Start(new ProcessStartInfo(UpdateInstaller.CmdPath,
                "/d /c \"chcp 65001 >nul & title AfsBench & echo O AfsBench está sendo atualizado. Espere: ele abre sozinho. & "
                + $"\"{Path.Combine(Environment.SystemDirectory, "ping.exe")}\" -n 8 127.0.0.1 >nul\"")
            { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory })?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
            .With(new FontManagerOptions { DefaultFamilyName = "Segoe UI" });
}
