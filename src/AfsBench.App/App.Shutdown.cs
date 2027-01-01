using AfsBench.App.Logging;
using AfsBench.App.Overlay;
using AfsBench.App.ViewModels;
using AfsBench.App.Views;
using AfsBench.Core.Formatting;
using AfsBench.Core.Games;
using AfsBench.Core.Hardware;
using AfsBench.Core.Reports;
using AfsBench.Core.Sensors;
using AfsBench.Core.Settings;
using AfsBench.Core.Storage;
using AfsBench.Core.Testing;
using AfsBench.Windows;
using AfsBench.Windows.Drivers;
using AfsBench.Windows.Games;
using AfsBench.Windows.Inventory;
using AfsBench.Windows.Sensors;
using AfsBench.Windows.Testing;
using AfsBench.Core.Benchmarks;
using AfsBench.Core.Sharing;
using AfsBench.Core.Benchmarks.Engines;
using AfsBench.Windows.Benchmarks;
using AfsBench.Core.Optimization;
using AfsBench.Windows.Optimization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace AfsBench.App;

public partial class App
{
    private string? gpuProfileFile;
    private GameLauncher launcher = null!;

    /// <summary>Se há perfil da placa aplicado, volta ao padrão de fábrica e, se voltou mesmo, apaga a marca.</summary>
    private void ResetGpuProfileIfMarked()
    {
        if (gpuProfileFile is null || !File.Exists(gpuProfileFile) || nvml is not { } reader)
            return;
        // Não voltou ao padrão: a marca fica, e a próxima abertura tenta de novo.
        if (!GpuProfiles.TryRestoreDefault(new NvmlTuner(reader)))
            return;
        try { File.Delete(gpuProfileFile); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private void Shutdown()
    {
        // Chamado pelo pedido de encerrar e pela saída: só a primeira vez faz o trabalho.
        if (shutDown)
            return;
        shutDown = true;
        var log = loggerFactory?.CreateLogger("Fechamento");
        var problems = new ShutdownSequence(log)
            // A janela some na hora: a limpeza (até 5 s esperando a Estabilidade gravar) continua sem ela parecer travada.
            .Step("esconder a janela", () =>
            {
                if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
                    window.Hide();
            })
            // Teste rodando: desliga as cargas antes de qualquer outra coisa.
            .Step("parar o teste", () => tests?.StopNow())
            // A Estabilidade pode estar rodando há uma hora: para e grava o tempo antes de fechar (espera até 5 s).
            .Step("parar o benchmark", () => benchmarks?.StopAndSave(TimeSpan.FromSeconds(5)))
            // Medição do custo do overlay em andamento: a chave do overlay volta a como estava.
            .Step("parar a medição do overlay", () => games?.StopCostMeasurement())
            .Step("parar a verificação de leitura velha", () => staleTimer?.Dispose())
            // Modo jogo é temporário: fechar o AfsBench volta o Windows ao normal. Se não der, volta na próxima abertura.
            .Step("desfazer o modo jogo", () =>
            {
                if (optimization is { IsOn: true } session)
                    LogOptimization("Modo jogo desfeito ao fechar o AfsBench", session.Restore());
            })
            // Modo RAM também é temporário: reabre o Explorer e devolve os serviços. Se não der, volta na próxima abertura.
            .Step("desfazer o Modo RAM", () =>
            {
                if (ramMode is { IsOn: true } ram)
                    LogRamMode("Modo RAM desfeito ao fechar o AfsBench", ram.TurnOff());
                ramMode?.Dispose();
            }, TimeSpan.FromSeconds(45))
            .Step("voltar o perfil da placa", ResetGpuProfileIfMarked, TimeSpan.FromSeconds(3))
            .Step("voltar o plano de energia", () => launcher?.RestorePlanIfMarked(), TimeSpan.FromSeconds(3))
            .Step("parar o teste de memória", () => memory?.StopNow())
            .Step("parar a carga da CPU", () => cpuRamLoad?.Stop(), TimeSpan.FromSeconds(4))
            .Step("parar a carga da placa", () => gpuLoad?.Stop(), TimeSpan.FromSeconds(4))
            .Step("aviso de USB", () => devices?.Dispose())
            .Step("mapa da máquina", () => machineLayout?.Dispose())
            .Step("aviso no canto", () => toast?.Close())
            .Step("overlay", () => overlay?.Dispose())
            .Step("teclas de captura", () => captureKeys?.Dispose())
            .Step("rastreador de jogos", () => gameTracker?.Dispose(), TimeSpan.FromSeconds(3))
            // Sensores param antes de liberar a DLL da NVIDIA, que eles ainda podem estar usando.
            .Step("parar a leitura dos sensores", () => engine?.StopAsync().GetAwaiter().GetResult(), TimeSpan.FromSeconds(3))
            .Step("fechar os sensores", () => sensorProvider?.Dispose(), TimeSpan.FromSeconds(3))
            .Step("liberar a NVIDIA", () => nvml?.Dispose(), TimeSpan.FromSeconds(2))
            .Run();
        if (problems.Count > 0)
            log?.LogWarning("Fechamento terminou com {Count} passo(s) com problema: {Steps}", problems.Count, string.Join(", ", problems));
        loggerFactory?.Dispose();
    }
}
